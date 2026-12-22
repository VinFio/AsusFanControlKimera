using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using AsusFanControlKimera.Diagnostics;
using AsusFanControlKimera.Localization;
using AsusFanControlKimera.Properties;
using AsusFanControlKimera.Security;
using AsusFanControlKimera.Setup;
using AsusFanControlKimera.UI;

namespace AsusFanControlKimera
{
    internal static class Program
    {
        private const string RestartArgument = "--restart";
        private const string StartupIdPrefix = "--startup-id=";
        private const string LanguagePrefix = "--language=";
        private const string UserUiLanguagePrefix = "--user-ui-language=";
        private const string StartupReadyEventPrefix = @"Global\AsusFanControlKimera.StartupReady.";
        private const string StartupFailedEventPrefix = @"Global\AsusFanControlKimera.StartupFailed.";
        private const int ErrorCancelled = 1223;
        private const int RestartWaitTimeoutMs = 20000;
        private const int PsExecExitTimeoutMs = 30000;
        private const int StartupConfirmTimeoutMs = 45000;
        private const int OutputFlushTimeoutMs = 500;
        private const int MaxCapturedOutputChars = 2048;
        private const int MaxDialogOutputChars = 500;

        private static string startupId;
        private static int startupSignalSent;

        internal static string InteractiveUserSid { get; private set; }
        internal static string InteractiveUserLanguage { get; private set; }

        [STAThread]
        private static void Main(string[] args)
        {
            startupId = ReadStartupId(args);
            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                bool isSystem;
                bool isAdmin;
                GetCurrentPrivilegeState(out isSystem, out isAdmin);
                bool restarting = args.Any(argument =>
                    string.Equals(argument, RestartArgument, StringComparison.OrdinalIgnoreCase));
                bool runningInstalled = Installer.IsRunningFromInstallDirectory;

                DiagnosticLogger.LogStartup("STARTUP", string.Format(
                    "Starting AsusFanControlKimera v{0}; mode={1}; isSystem={2}; isAdmin={3}; restart={4}; session={5}; os={6}; x64={7}; exe={8}",
                    Installer.CurrentVersion,
                    runningInstalled ? "installed" : "portable",
                    isSystem,
                    isAdmin,
                    restarting,
                    GetCurrentSessionId(),
                    Environment.OSVersion.VersionString,
                    Environment.Is64BitProcess,
                    Application.ExecutablePath));

                try
                {
                    InteractiveUserLanguage = ReadUserUiLanguageArgument(args) ??
                        Strings.DetectWindowsLanguage();
                    string initialSid = isSystem ? ReadInteractiveUserSid(args) : null;
                    if (isSystem && string.IsNullOrEmpty(initialSid))
                        initialSid = TryReadLegacyOwnerSid();
                    string legacyOwnerSid = isSystem ? TryReadLegacyOwnerSid() : null;
                    string languageSource;
                    string resolvedLanguage = ResolveStartupLanguage(
                        args, isSystem, initialSid, legacyOwnerSid, out languageSource);
                    Strings.SetLanguage(resolvedLanguage);
                    DiagnosticLogger.LogStartup("SETTINGS", string.Format(
                        "Startup language selected: {0} (source={1}; userUiLanguage={2}; windowsUiCulture={3})",
                        Strings.CurrentLanguage,
                        languageSource,
                        InteractiveUserLanguage ?? "-",
                        string.IsNullOrEmpty(Strings.WindowsUiCultureName)
                            ? "-"
                            : Strings.WindowsUiCultureName));
                }
                catch (Exception ex)
                {
                    Strings.SetLanguage(Strings.English);
                    DiagnosticLogger.LogStartup("ERROR",
                        "Failed to resolve startup language; falling back to English: " + ex);
                    throw;
                }

                if (!EnsureSystemIdentity(args))
                    return;

                using (var mutex = new Mutex(false, @"Global\AsusFanControlKimera.SingleInstance"))
                {
                    // Dopo "Ripristina impostazioni" la nuova istanza attende che la
                    // precedente abbia rilasciato le ventole e sia terminata.
                    if (restarting)
                        DiagnosticLogger.LogStartup("STARTUP",
                            "Restart mode active; waiting up to " + RestartWaitTimeoutMs + " ms for previous instance.");

                    bool abandoned;
                    if (!AcquireSingleInstance(mutex, restarting ? RestartWaitTimeoutMs : 0, out abandoned))
                    {
                        DiagnosticLogger.LogStartup("STARTUP",
                            "Another instance is already running; exiting normally.");
                        SignalStartupReady();
                        MessageBox.Show(Strings.Get("AlreadyRunning"), "Kimera",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }
                    DiagnosticLogger.LogStartup("STARTUP", abandoned
                        ? "Single-instance mutex acquired (abandoned mutex from previous instance)."
                        : "Single-instance mutex acquired.");

                    try
                    {
                        ApplyPostMutexSystemSettings(args);
                        RunApplication();
                    }
                    finally
                    {
                        mutex.ReleaseMutex();
                    }
                }
            }
            catch (Exception ex)
            {
                DiagnosticLogger.LogStartup("FATAL", "Unhandled startup exception: " + ex);
                SignalStartupFailed();
                MessageBox.Show(
                    Strings.Format("StartupFailedText", ex.Message, FormatStartupLogHint()),
                    Strings.Get("ErrorTitle"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static void RunApplication()
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            MainForm mainForm = null;
            Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
            {
                DiagnosticLogger.LogStartup("ERROR", "Unhandled UI exception: " + e.Exception);
                if (mainForm != null)
                    mainForm.HandleUnhandledException(e.Exception);
                MessageBox.Show(e.Exception.Message, Strings.Get("ErrorTitle"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            };
            AppDomain.CurrentDomain.UnhandledException += delegate
                (object sender, UnhandledExceptionEventArgs e)
            {
                string details = Convert.ToString(e.ExceptionObject ?? "unknown");
                DiagnosticLogger.Log("ERROR", "Eccezione fatale: " + details);
                DiagnosticLogger.LogStartup("FATAL",
                    "Unhandled AppDomain exception (terminating=" + e.IsTerminating + "): " + details);
                if (mainForm != null)
                    mainForm.TryEmergencyReleaseHardware();
            };

            // Permette all'installazione di un aggiornamento di chiudere questa
            // istanza in modo ordinato (ventole restituite al firmware).
            using (EventWaitHandle shutdown = CreateShutdownEvent())
            {
                RegisteredWaitHandle registration = shutdown == null ? null :
                    ThreadPool.RegisterWaitForSingleObject(shutdown, delegate
                    {
                        MainForm form = mainForm;
                        if (form != null)
                            form.RequestShutdown();
                    }, null, Timeout.Infinite, true);
                try
                {
                    mainForm = new MainForm(SignalStartupReady);
                    SignalStartupReady();
                    DiagnosticLogger.LogStartup("STARTUP", "Entering main message loop.");
                    Application.Run(mainForm);
                    DiagnosticLogger.LogStartup("STARTUP", "Application exited normally.");
                }
                catch
                {
                    // Rilascia le ventole prima di lasciare il mutex di istanza singola.
                    if (mainForm != null)
                        mainForm.TryEmergencyReleaseHardware();
                    throw;
                }
                finally
                {
                    if (registration != null)
                        registration.Unregister(null);
                }
            }
        }

        private static EventWaitHandle CreateShutdownEvent()
        {
            try
            {
                bool created;
                EventWaitHandle handle = CreatePrivilegedEvent(Installer.ShutdownEventName,
                    EventResetMode.AutoReset, out created);
                DiagnosticLogger.LogStartup("STARTUP",
                    "Shutdown event ready (created=" + created + ").");
                return handle;
            }
            catch (Exception ex)
            {
                DiagnosticLogger.Log("ERROR", "Evento di chiusura non disponibile: " + ex);
                DiagnosticLogger.LogStartup("ERROR", "Shutdown event unavailable: " + ex);
                return null;
            }
        }

        private static EventWaitHandle CreatePrivilegedEvent(string name,
            EventResetMode mode, out bool created)
        {
            // Solo SYSTEM e gli amministratori possono accedere all'evento.
            var security = new EventWaitHandleSecurity();
            security.AddAccessRule(new EventWaitHandleAccessRule(FileSystemTrust.SystemSid,
                EventWaitHandleRights.FullControl, AccessControlType.Allow));
            security.AddAccessRule(new EventWaitHandleAccessRule(FileSystemTrust.AdministratorsSid,
                EventWaitHandleRights.FullControl, AccessControlType.Allow));
            return new EventWaitHandle(false, mode, name, out created, security);
        }

        private static bool AcquireSingleInstance(Mutex mutex, int timeout, out bool abandoned)
        {
            abandoned = false;
            try
            {
                return mutex.WaitOne(timeout);
            }
            catch (AbandonedMutexException)
            {
                // L'istanza precedente è terminata senza rilasciare il mutex:
                // la proprietà passa comunque a questo processo.
                abandoned = true;
                return true;
            }
        }

        /// <summary>
        /// Avvia una nuova istanza con lo stesso token (SYSTEM, sessione interattiva).
        /// La nuova istanza attende la chiusura di quella corrente.
        /// </summary>
        internal static void StartReplacementInstance()
        {
            StartReplacementInstance(Application.ExecutablePath);
        }

        internal static void StartReplacementInstance(string executable)
        {
            string arguments = RestartArgument;
            if (!string.IsNullOrEmpty(InteractiveUserSid))
                arguments += " --interactive-user-sid=\"" + InteractiveUserSid + "\"";
            string userUiLanguage = Strings.NormalizeLanguage(InteractiveUserLanguage);
            if (userUiLanguage != null)
                arguments += " " + UserUiLanguagePrefix + "\"" + userUiLanguage + "\"";
            Process.Start(new ProcessStartInfo
            {
                FileName = executable,
                Arguments = arguments,
                WorkingDirectory = Path.GetDirectoryName(executable),
                UseShellExecute = false
            });
        }

        private static bool EnsureSystemIdentity(string[] args)
        {
            using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
            {
                if (identity.IsSystem)
                {
                    // Nessuna scrittura sulle impostazioni SYSTEM prima di acquisire
                    // il mutex di istanza singola.
                    InteractiveUserSid = ReadInteractiveUserSid(args);
                    if (string.IsNullOrEmpty(InteractiveUserSid))
                        InteractiveUserSid = TryReadLegacyOwnerSid();
                    DiagnosticLogger.LogStartup("SYSTEM",
                        "Running as SYSTEM (interactiveUserSid=" +
                        (InteractiveUserSid ?? "-") + "; startupId=" +
                        (string.IsNullOrEmpty(startupId) ? "-" : startupId) + ").");
                    return true;
                }

                InteractiveUserSid = identity.User == null
                    ? null
                    : NormalizeSid(identity.User.Value);

                var principal = new WindowsPrincipal(identity);
                if (!principal.IsInRole(WindowsBuiltInRole.Administrator))
                {
                    DiagnosticLogger.LogStartup("ELEVATION",
                        "Process is not elevated; requesting UAC elevation.");
                    try
                    {
                        string arguments = LanguagePrefix + "\"" + Strings.CurrentLanguage + "\"";
                        if (!string.IsNullOrEmpty(InteractiveUserLanguage))
                            arguments += " " + UserUiLanguagePrefix + "\"" + InteractiveUserLanguage + "\"";
                        Process.Start(new ProcessStartInfo
                        {
                            FileName = Application.ExecutablePath,
                            Arguments = arguments,
                            UseShellExecute = true,
                            Verb = "runas",
                            WorkingDirectory = Application.StartupPath
                        });
                        DiagnosticLogger.LogStartup("ELEVATION",
                            "Elevated process started; exiting non-elevated instance.");
                    }
                    catch (Win32Exception ex)
                    {
                        if (ex.NativeErrorCode == ErrorCancelled)
                        {
                            DiagnosticLogger.LogStartup("ELEVATION",
                                "Elevation cancelled by user (Win32 error 1223).");
                        }
                        else
                        {
                            DiagnosticLogger.LogStartup("ERROR",
                                "Elevation failed (Win32 error " + ex.NativeErrorCode + "): " + ex);
                            MessageBox.Show(
                                Strings.Format("ElevationRequired", ex.Message) + "\n\n" +
                                FormatStartupLogHint(),
                                "Kimera", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                    }
                    catch (Exception ex)
                    {
                        DiagnosticLogger.LogStartup("ERROR", "Elevation failed: " + ex);
                        MessageBox.Show(
                            Strings.Format("ElevationRequired", ex.Message) + "\n\n" +
                            FormatStartupLogHint(),
                            "Kimera", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                    return false;
                }
            }

            RunElevatedStage();
            return false;
        }

        private static void ApplyPostMutexSystemSettings(string[] args)
        {
            bool migrated = Settings.Default.EnsureMigrated();
            if (!migrated)
            {
                DiagnosticLogger.LogStartup("ERROR",
                    "Settings migration failed after mutex acquisition; settings writes suspended for this startup.");
            }

            string legacyOwnerSid = TryReadLegacyOwnerSid();
            string legacyLanguage = TryReadLegacyLanguage();
            if (string.IsNullOrEmpty(InteractiveUserSid) && !string.IsNullOrEmpty(legacyOwnerSid))
                InteractiveUserSid = legacyOwnerSid;

            string languageSource;
            string resolvedLanguage = ResolveStartupLanguage(
                args, true, InteractiveUserSid, legacyOwnerSid, out languageSource);
            Strings.SetLanguage(resolvedLanguage);
            DiagnosticLogger.LogStartup("SETTINGS", string.Format(
                "Post-mutex SYSTEM language resolved: {0} (source={1}; interactiveUserSid={2})",
                Strings.CurrentLanguage,
                languageSource,
                InteractiveUserSid ?? "-"));

            if (!migrated)
                return;

            if (legacyLanguage != null &&
                !string.IsNullOrEmpty(InteractiveUserSid) &&
                CanUseLegacyLanguageForUser(InteractiveUserSid, legacyOwnerSid) &&
                Installer.GetPreferredLanguage(InteractiveUserSid) == null)
            {
                Installer.SavePreferredLanguage(InteractiveUserSid, legacyLanguage);
            }

            if (!string.IsNullOrEmpty(InteractiveUserSid) &&
                CanUpdateLegacySettingsOwner(InteractiveUserSid, legacyOwnerSid, legacyLanguage) &&
                !string.Equals(Settings.Default.InteractiveUserSid, InteractiveUserSid, StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    Settings.Default.InteractiveUserSid = InteractiveUserSid;
                    Settings.Default.Save();
                }
                catch (Exception ex)
                {
                    DiagnosticLogger.LogStartup("ERROR",
                        "Failed to persist InteractiveUserSid in SYSTEM settings: " + ex);
                }
            }
        }

        internal static bool CanUseLegacyLanguageForUser(string userSid, string legacyOwnerSid)
        {
            if (string.IsNullOrEmpty(userSid) || string.IsNullOrEmpty(legacyOwnerSid))
                return true;
            return string.Equals(userSid, legacyOwnerSid, StringComparison.OrdinalIgnoreCase);
        }

        internal static bool CanUpdateLegacySettingsOwner(string userSid,
            string legacyOwnerSid, string legacyLanguage)
        {
            if (string.IsNullOrEmpty(legacyLanguage))
                return true;
            return CanUseLegacyLanguageForUser(userSid, legacyOwnerSid);
        }

        // Fase con privilegi di amministratore: installazione o aggiornamento se
        // necessari, quindi avvio come SYSTEM tramite PsExec.
        private static void RunElevatedStage()
        {
            string target = Application.ExecutablePath;
            Version installedVersion = Installer.InstalledVersion;
            bool updateAvailable = installedVersion != null && installedVersion < Installer.CurrentVersion;
            DiagnosticLogger.LogStartup("ELEVATED", string.Format(
                "Entered elevated stage (installedVersion={0}; updateAvailable={1}; fromInstallDir={2}).",
                installedVersion == null ? "none" : installedVersion.ToString(),
                updateAvailable,
                Installer.IsRunningFromInstallDirectory));

            bool justInstalled = false;
            // Una cartella accettata con "Esegui da qui" non chiede più nulla,
            // salvo quando questa copia può aggiornare quella installata.
            if (!Installer.IsRunningFromInstallDirectory &&
                (updateAvailable || !Installer.IsUnprotectedLocationAccepted(Application.StartupPath)))
            {
                InstallAction action = AskInstallation();
                DiagnosticLogger.LogStartup("INSTALL", "User selected action: " + action);
                switch (action)
                {
                    case InstallAction.Install:
                        if (!Installer.Install(InteractiveUserSid))
                        {
                            DiagnosticLogger.LogStartup("INSTALL",
                                "Installation did not complete (cancelled or error shown).");
                            return;
                        }
                        target = Installer.InstalledExecutable;
                        justInstalled = true;
                        DiagnosticLogger.LogStartup("INSTALL",
                            "Installation completed; target=" + target);
                        break;
                    case InstallAction.RunInstalled:
                        target = Installer.InstalledExecutable;
                        break;
                    case InstallAction.RunHere:
                        // Scelta consapevole (il messaggio spiega il rischio): non
                        // viene più chiesta per questa cartella.
                        Installer.AcceptUnprotectedLocation(Application.StartupPath);
                        break;
                    default:
                        DiagnosticLogger.LogStartup("INSTALL",
                            "Installation prompt cancelled by user.");
                        return;
                }
            }

            string directory = Path.GetDirectoryName(target);
            bool installed = Installer.IsInstallDirectory(directory);
            DiagnosticLogger.LogStartup("PSEXEC", string.Format(
                "Preparing launch target={0}; mode={1}",
                target, installed ? "installed" : "portable"));

            bool psExecCancelled = false;
            string psExec = installed
                ? Installer.EnsureInstalledPsExec(out psExecCancelled)
                : Installer.FindSignedPsExec();
            if (psExec == null)
            {
                if (psExecCancelled)
                    return;
                DiagnosticLogger.LogStartup("ERROR",
                    "PsExec unavailable or signature invalid (installed=" + installed + ").");
                // EnsureInstalledPsExec mostra già il proprio messaggio.
                if (!installed)
                {
                    MessageBox.Show(
                        Strings.Get("PsExecMissingText") + "\n\n" +
                        FormatStartupLogHint(),
                        Strings.Get("PsExecMissingTitle"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                return;
            }
            if (!ConfirmProtectedLocation(target, psExec))
            {
                DiagnosticLogger.LogStartup("STARTUP",
                    "Startup cancelled by user at unprotected location warning.");
                return;
            }

            // Abilita l'handshake per la copia corrente, per una nuova installazione
            // o per un eseguibile installato compatibile rilevato dai marker del binario.
            bool expectHandshake = justInstalled ||
                Installer.PathsEqual(target, Application.ExecutablePath) ||
                TargetSupportsStartupHandshake(target);
            LaunchAsSystem(psExec, target, directory, expectHandshake);
        }

        internal static bool TargetSupportsStartupHandshake(string executablePath)
        {
            const long maxInspectBytes = 16L * 1024L * 1024L;
            const int chunkSize = 64 * 1024;
            if (string.IsNullOrEmpty(executablePath))
                return false;
            try
            {
                var info = new FileInfo(executablePath);
                if (!info.Exists || info.Length == 0 || info.Length > maxInspectBytes)
                    return false;

                byte[] readyMarker = Encoding.Unicode.GetBytes(StartupReadyEventPrefix);
                byte[] argMarker = Encoding.Unicode.GetBytes(StartupIdPrefix);
                bool foundReady = false;
                bool foundArg = false;
                int maxOverlap = Math.Max(readyMarker.Length, argMarker.Length) - 1;
                byte[] buffer = new byte[chunkSize + maxOverlap];
                int carry = 0;

                using (var stream = new FileStream(executablePath, FileMode.Open,
                    FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    while (true)
                    {
                        int read = stream.Read(buffer, carry, chunkSize);
                        if (read <= 0)
                            break;
                        int length = carry + read;
                        if (!foundReady && ContainsBytes(buffer, length, readyMarker))
                            foundReady = true;
                        if (!foundArg && ContainsBytes(buffer, length, argMarker))
                            foundArg = true;
                        if (foundReady && foundArg)
                            return true;

                        carry = Math.Min(maxOverlap, length);
                        Buffer.BlockCopy(buffer, length - carry, buffer, 0, carry);
                    }
                }
                return false;
            }
            catch
            {
                return false;
            }
        }

        private static bool ContainsBytes(byte[] haystack, int haystackLength, byte[] needle)
        {
            if (needle.Length == 0 || haystackLength < needle.Length)
                return false;
            int limit = haystackLength - needle.Length;
            byte first = needle[0];
            for (int i = 0; i <= limit; i++)
            {
                if (haystack[i] != first)
                    continue;
                int j = 1;
                while (j < needle.Length && haystack[i + j] == needle[j])
                    j++;
                if (j == needle.Length)
                    return true;
            }
            return false;
        }

        internal static string FormatStartupLogHint()
        {
            return DiagnosticLogger.HasWrittenStartupLog
                ? Strings.Format("StartupLogHint", DiagnosticLogger.ActiveStartupLogPath)
                : Strings.Get("StartupLogUnavailable");
        }

        private static void LaunchAsSystem(string psExec, string target, string directory,
            bool expectHandshake)
        {
            string launchId = null;
            EventWaitHandle readyEvent = null;
            EventWaitHandle failedEvent = null;
            if (expectHandshake)
            {
                if (!TryCreateHandshakeEvents(out launchId, out readyEvent, out failedEvent))
                    return;
            }
            else
            {
                DiagnosticLogger.LogStartup("PSEXEC",
                    "Launching pre-existing installed executable without startup handshake for backward compatibility: " +
                    target);
            }

            try
            {
                string arguments = "-accepteula -i -s -d \"" + target +
                    "\" --interactive-user-sid=\"" + InteractiveUserSid +
                    "\" " + LanguagePrefix + "\"" + Strings.CurrentLanguage + "\"";
                if (!string.IsNullOrEmpty(InteractiveUserLanguage))
                    arguments += " " + UserUiLanguagePrefix + "\"" + InteractiveUserLanguage + "\"";
                if (readyEvent != null && failedEvent != null)
                    arguments += " " + StartupIdPrefix + "\"" + launchId + "\"";

                DiagnosticLogger.LogStartup("PSEXEC", string.Format(
                    "Executing PsExec: file={0}; target={1}; workingDir={2}; handshake={3}",
                    psExec, target, directory, readyEvent != null));

                var standardOutput = new BoundedOutputBuffer(MaxCapturedOutputChars);
                var standardError = new BoundedOutputBuffer(MaxCapturedOutputChars);
                var stopwatch = Stopwatch.StartNew();

                using (var stdoutDone = new ManualResetEvent(false))
                using (var stderrDone = new ManualResetEvent(false))
                using (var process = new Process())
                {
                    process.StartInfo = new ProcessStartInfo
                    {
                        FileName = psExec,
                        Arguments = arguments,
                        WorkingDirectory = directory,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true
                    };
                    process.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
                    {
                        if (e.Data == null)
                            stdoutDone.Set();
                        else
                            standardOutput.AppendLine(e.Data);
                    };
                    process.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e)
                    {
                        if (e.Data == null)
                            stderrDone.Set();
                        else
                            standardError.AppendLine(e.Data);
                    };

                    if (!process.Start())
                    {
                        DiagnosticLogger.LogStartup("ERROR",
                            "Process.Start returned false for PsExec.");
                        MessageBox.Show(
                            Strings.Format("LaunchSystemFailed", "Process.Start returned false.") +
                            "\n\n" + FormatStartupLogHint(),
                            "Kimera", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }

                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();
                    try
                    {
                        bool exited = process.WaitForExit(PsExecExitTimeoutMs);
                        long psExecElapsedMs = stopwatch.ElapsedMilliseconds;

                        if (!exited)
                        {
                            string outputSummary = FormatOutputForLog(
                                standardOutput.ToString(), standardError.ToString());
                            if (expectHandshake)
                            {
                                int immediateStatus = WaitForHandshake(readyEvent, failedEvent, 0);
                                if (immediateStatus == 0)
                                {
                                    DiagnosticLogger.LogStartup("WARNING", string.Format(
                                        "PsExec timed out after {0} ms, but SYSTEM instance confirmed initialization. {1}",
                                        psExecElapsedMs, outputSummary));
                                    return;
                                }
                                if (immediateStatus == 1)
                                {
                                    DiagnosticLogger.LogStartup("ERROR", string.Format(
                                        "PsExec timed out after {0} ms and SYSTEM instance reported startup failure. {1}",
                                        psExecElapsedMs, outputSummary));
                                    return;
                                }
                            }

                            DiagnosticLogger.LogStartup("ERROR", string.Format(
                                "PsExec timed out after {0} ms without exit confirmation. {1}",
                                psExecElapsedMs, outputSummary));
                            string details = FormatOutputForDialog(
                                standardOutput.ToString(), standardError.ToString());
                            MessageBox.Show(
                                Strings.Format("LaunchSystemTimeout",
                                    PsExecExitTimeoutMs / 1000, details, FormatStartupLogHint()),
                                "Kimera", MessageBoxButtons.OK, MessageBoxIcon.Error);
                            return;
                        }

                        // Attende in modo limitato (compatibile STA) il completamento
                        // dei buffer asincroni stdout/stderr dopo l'uscita di PsExec.
                        FlushAsyncOutput(stdoutDone, stderrDone, OutputFlushTimeoutMs);

                        int exitCode = process.ExitCode;
                        if (!expectHandshake)
                        {
                            // Con -d PsExec restituisce in genere il PID del processo avviato:
                            // un codice diverso da zero non indica automaticamente un errore.
                            DiagnosticLogger.LogStartup("PSEXEC", string.Format(
                                "PsExec exited (legacy mode, no handshake): exitCode={0}; elapsedMs={1}. {2}",
                                exitCode, psExecElapsedMs,
                                FormatOutputForLog(standardOutput.ToString(), standardError.ToString())));
                            return;
                        }

                        int waitResult = WaitForHandshake(readyEvent, failedEvent, StartupConfirmTimeoutMs);
                        string psExecOutput = FormatOutputForLog(
                            standardOutput.ToString(), standardError.ToString());
                        DiagnosticLogger.LogStartup("PSEXEC", string.Format(
                            "PsExec exited: exitCode={0}; elapsedMs={1}; totalElapsedMs={2}; handshake={3}. {4}",
                            exitCode, psExecElapsedMs, stopwatch.ElapsedMilliseconds,
                            waitResult == 0 ? "ready" : waitResult == 1 ? "failed" : "timeout",
                            psExecOutput));

                        if (waitResult == 0)
                        {
                            DiagnosticLogger.LogStartup("SYSTEM",
                                "SYSTEM instance initialization confirmed.");
                            return;
                        }
                        if (waitResult == 1)
                        {
                            DiagnosticLogger.LogStartup("ERROR",
                                "SYSTEM instance reported startup failure (error dialog shown by SYSTEM process).");
                            return;
                        }

                        DiagnosticLogger.LogStartup("ERROR", string.Format(
                            "SYSTEM instance did not confirm initialization within {0} ms (PsExec exitCode={1}).",
                            StartupConfirmTimeoutMs, exitCode));
                        string dialogDetails = FormatOutputForDialog(
                            standardOutput.ToString(), standardError.ToString());
                        MessageBox.Show(
                            Strings.Format("LaunchSystemUnconfirmed",
                                StartupConfirmTimeoutMs / 1000,
                                exitCode,
                                dialogDetails,
                                FormatStartupLogHint()),
                            "Kimera", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                    finally
                    {
                        try { process.CancelOutputRead(); } catch { }
                        try { process.CancelErrorRead(); } catch { }
                    }
                }
            }
            catch (Exception ex)
            {
                DiagnosticLogger.LogStartup("ERROR", "PsExec execution failed: " + ex);
                MessageBox.Show(
                    Strings.Format("LaunchSystemFailed", ex.Message) + "\n\n" +
                    FormatStartupLogHint(),
                    "Kimera", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                DisposeQuietly(readyEvent);
                DisposeQuietly(failedEvent);
            }
        }

        private static bool TryCreateHandshakeEvents(out string launchId,
            out EventWaitHandle readyEvent, out EventWaitHandle failedEvent)
        {
            launchId = null;
            readyEvent = null;
            failedEvent = null;
            string lastError = "unknown error";

            for (int attempt = 1; attempt <= 2; attempt++)
            {
                string candidateId = Guid.NewGuid().ToString("N");
                EventWaitHandle candidateReady = null;
                EventWaitHandle candidateFailed = null;
                try
                {
                    bool readyCreated;
                    bool failedCreated;
                    candidateReady = CreatePrivilegedEvent(StartupReadyEventPrefix + candidateId,
                        EventResetMode.ManualReset, out readyCreated);
                    candidateFailed = CreatePrivilegedEvent(StartupFailedEventPrefix + candidateId,
                        EventResetMode.ManualReset, out failedCreated);
                    if (readyCreated && failedCreated)
                    {
                        launchId = candidateId;
                        readyEvent = candidateReady;
                        failedEvent = candidateFailed;
                        return true;
                    }

                    lastError = "Handshake event name collision (attempt " + attempt + ").";
                    DiagnosticLogger.LogStartup("ERROR", lastError);
                    DisposeQuietly(candidateReady);
                    DisposeQuietly(candidateFailed);
                }
                catch (Exception ex)
                {
                    lastError = ex.Message;
                    DiagnosticLogger.LogStartup("ERROR",
                        "Could not create startup handshake events: " + ex);
                    DisposeQuietly(candidateReady);
                    DisposeQuietly(candidateFailed);
                    break;
                }
            }

            MessageBox.Show(
                Strings.Format("LaunchSystemHandshakeFailed", lastError,
                    FormatStartupLogHint()),
                Strings.Get("ErrorTitle"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }

        private static void FlushAsyncOutput(ManualResetEvent stdoutDone,
            ManualResetEvent stderrDone, int timeoutMs)
        {
            var deadline = Stopwatch.StartNew();
            try
            {
                int remaining = Math.Max(0, timeoutMs - (int)deadline.ElapsedMilliseconds);
                stdoutDone.WaitOne(remaining);
                remaining = Math.Max(0, timeoutMs - (int)deadline.ElapsedMilliseconds);
                stderrDone.WaitOne(remaining);
            }
            catch
            {
            }
        }

        private static int WaitForHandshake(EventWaitHandle readyEvent,
            EventWaitHandle failedEvent, int timeoutMs)
        {
            if (readyEvent == null || failedEvent == null)
                return WaitHandle.WaitTimeout;
            return WaitHandle.WaitAny(new WaitHandle[] { readyEvent, failedEvent }, timeoutMs);
        }

        private static void SignalStartupReady()
        {
            SignalStartupEvent(StartupReadyEventPrefix, "ready");
        }

        private static void SignalStartupFailed()
        {
            SignalStartupEvent(StartupFailedEventPrefix, "failed");
        }

        private static void SignalStartupEvent(string eventPrefix, string label)
        {
            if (string.IsNullOrEmpty(startupId))
                return;
            if (Interlocked.Exchange(ref startupSignalSent, 1) != 0)
                return;
            try
            {
                using (EventWaitHandle handle = EventWaitHandle.OpenExisting(
                    eventPrefix + startupId, EventWaitHandleRights.Modify))
                    handle.Set();
                DiagnosticLogger.LogStartup("SYSTEM",
                    "Signaled startup " + label + " event to launcher.");
            }
            catch (Exception ex)
            {
                DiagnosticLogger.LogStartup("WARNING",
                    "Could not signal startup " + label + " event: " + ex.Message);
            }
        }

        private static string ResolveStartupLanguage(string[] args, bool isSystem,
            string interactiveSid, string legacyOwnerSid, out string source)
        {
            string argLanguage = ReadLanguageArgument(args);
            string userUiLanguage = ReadUserUiLanguageArgument(args);
            if (isSystem)
            {
                string savedRegistry = Installer.GetPreferredLanguage(interactiveSid);
                if (savedRegistry != null)
                {
                    source = "user-registry";
                    return savedRegistry;
                }

                string savedSetting = TryReadLegacyLanguage();
                if (savedSetting != null && CanUseLegacyLanguageForUser(interactiveSid, legacyOwnerSid))
                {
                    source = "legacy-settings";
                    return savedSetting;
                }

                if (argLanguage != null)
                {
                    source = "launcher-arg";
                    return argLanguage;
                }

                if (userUiLanguage != null)
                {
                    source = "user-ui-language";
                    return userUiLanguage;
                }

                source = "windows-ui-culture";
                return Strings.DetectWindowsLanguage();
            }

            if (argLanguage != null)
            {
                source = "launcher-arg";
                return argLanguage;
            }

            string userRegistryLanguage = Installer.GetPreferredLanguage(null);
            if (userRegistryLanguage != null)
            {
                source = "user-registry";
                return userRegistryLanguage;
            }

            string userSetting = TryReadLegacyLanguage();
            if (userSetting != null)
            {
                source = "settings";
                return userSetting;
            }

            if (userUiLanguage != null)
            {
                source = "user-ui-language";
                return userUiLanguage;
            }

            source = "windows-ui-culture";
            return Strings.DetectWindowsLanguage();
        }

        private static string TryReadLegacyOwnerSid()
        {
            try
            {
                return NormalizeSid(Settings.Default.InteractiveUserSid);
            }
            catch
            {
                return null;
            }
        }

        private static string TryReadLegacyLanguage()
        {
            try
            {
                return Strings.NormalizeLanguage(Settings.Default.Language);
            }
            catch
            {
                return null;
            }
        }

        private static string ReadUserUiLanguageArgument(string[] args)
        {
            return ReadNormalizedLanguageArgument(args, UserUiLanguagePrefix);
        }

        private static string ReadLanguageArgument(string[] args)
        {
            return ReadNormalizedLanguageArgument(args, LanguagePrefix);
        }

        private static string ReadNormalizedLanguageArgument(string[] args, string prefix)
        {
            if (args == null)
                return null;
            foreach (string argument in args)
            {
                if (!argument.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    continue;
                string candidate = argument.Substring(prefix.Length).Trim('"');
                return Strings.NormalizeLanguage(candidate);
            }
            return null;
        }

        private static string ReadStartupId(string[] args)
        {
            if (args == null)
                return null;
            foreach (string argument in args)
            {
                if (!argument.StartsWith(StartupIdPrefix, StringComparison.OrdinalIgnoreCase))
                    continue;
                string candidate = argument.Substring(StartupIdPrefix.Length).Trim('"');
                Guid parsed;
                if (Guid.TryParseExact(candidate, "N", out parsed))
                    return parsed.ToString("N");
                return null;
            }
            return null;
        }

        private static void GetCurrentPrivilegeState(out bool isSystem, out bool isAdmin)
        {
            isSystem = false;
            isAdmin = false;
            try
            {
                using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
                {
                    isSystem = identity.IsSystem;
                    isAdmin = isSystem || new WindowsPrincipal(identity)
                        .IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
            }
        }

        private static int GetCurrentSessionId()
        {
            try
            {
                using (Process process = Process.GetCurrentProcess())
                    return process.SessionId;
            }
            catch
            {
                return -1;
            }
        }

        private static string FormatOutputForLog(string stdout, string stderr)
        {
            return string.Format("stdout={0}; stderr={1}",
                string.IsNullOrWhiteSpace(stdout) ? "-" : stdout.Trim(),
                string.IsNullOrWhiteSpace(stderr) ? "-" : stderr.Trim());
        }

        private static string FormatOutputForDialog(string stdout, string stderr)
        {
            var combined = new StringBuilder();
            if (!string.IsNullOrWhiteSpace(stderr))
                combined.Append(stderr.Trim());
            if (!string.IsNullOrWhiteSpace(stdout))
            {
                if (combined.Length > 0)
                    combined.Append("\n");
                combined.Append(stdout.Trim());
            }
            if (combined.Length == 0)
                return string.Empty;
            string text = combined.ToString();
            if (text.Length > MaxDialogOutputChars)
                text = text.Substring(0, MaxDialogOutputChars) + "...";
            return Strings.Format("LaunchSystemOutputDetails", text);
        }

        private static void DisposeQuietly(IDisposable disposable)
        {
            if (disposable != null)
            {
                try { disposable.Dispose(); } catch { }
            }
        }

        private sealed class BoundedOutputBuffer
        {
            private readonly object sync = new object();
            private readonly StringBuilder buffer = new StringBuilder();
            private readonly int maxChars;

            internal BoundedOutputBuffer(int maxChars)
            {
                this.maxChars = maxChars;
            }

            internal void AppendLine(string line)
            {
                if (line == null)
                    return;
                lock (sync)
                {
                    if (buffer.Length >= maxChars)
                        return;
                    if (buffer.Length > 0)
                        buffer.Append(' ');
                    int remaining = maxChars - buffer.Length;
                    if (line.Length <= remaining)
                        buffer.Append(line);
                    else
                        buffer.Append(line, 0, remaining);
                }
            }

            public override string ToString()
            {
                lock (sync)
                    return buffer.ToString();
            }
        }

        private enum InstallAction { Cancel, Install, RunInstalled, RunHere }

        private static InstallAction AskInstallation()
        {
            Version current = Installer.CurrentVersion;
            Version installed = Installer.InstalledVersion;
            string title = Strings.Get("InstallTitle");
            string cancel = Strings.Get("Cancel");

            if (installed == null)
            {
                int answer = ChoiceDialog.Show(title,
                    Strings.Format("InstallPrompt", Installer.InstallDirectory), SystemIcons.Question,
                    new[] { Strings.Get("InstallButton"), Strings.Get("RunHereButton"), cancel }, 0, 2);
                return answer == 0 ? InstallAction.Install
                    : answer == 1 ? InstallAction.RunHere : InstallAction.Cancel;
            }

            if (installed < current)
            {
                int answer = ChoiceDialog.Show(title,
                    Strings.Format("UpdatePrompt", installed, Installer.InstallDirectory, current),
                    SystemIcons.Question,
                    new[] { Strings.Get("UpdateButton"), Strings.Get("RunInstalledButton"), cancel }, 0, 2);
                return answer == 0 ? InstallAction.Install
                    : answer == 1 ? InstallAction.RunInstalled : InstallAction.Cancel;
            }

            int choice = ChoiceDialog.Show(title,
                Strings.Format("InstalledPrompt", installed, Installer.InstallDirectory),
                SystemIcons.Information,
                new[] { Strings.Get("RunInstalledButton"), Strings.Get("RunHereButton"), cancel }, 0, 2);
            return choice == 0 ? InstallAction.RunInstalled
                : choice == 1 ? InstallAction.RunHere : InstallAction.Cancel;
        }

        private static string ReadInteractiveUserSid(string[] args)
        {
            const string prefix = "--interactive-user-sid=";
            foreach (string argument in args)
            {
                if (argument.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return NormalizeSid(argument.Substring(prefix.Length).Trim('"'));
            }
            return null;
        }

        internal static string NormalizeSid(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;
            try
            {
                return new SecurityIdentifier(value).Value;
            }
            catch
            {
                return null;
            }
        }

        // Kimera, AsusWinIO64.dll e PsExec vengono eseguiti come SYSTEM: se un account
        // non amministratore può modificarli, può ottenere privilegi SYSTEM.
        private static bool ConfirmProtectedLocation(string executable, string psExec)
        {
            string directory = Path.GetDirectoryName(executable);
            var candidates = new List<string>
            {
                directory,
                executable,
                Path.Combine(directory, "AsusWinIO64.dll"),
                executable + ".config",
                Path.GetDirectoryName(psExec),
                psExec
            };
            List<string> unprotected = candidates
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(path => File.Exists(path) || Directory.Exists(path))
                .Where(IsUnprotected)
                .ToList();
            if (unprotected.Count == 0 || Installer.IsUnprotectedLocationAccepted(directory))
                return true;

            DialogResult answer = MessageBox.Show(
                Strings.Format("UnprotectedLocationText", string.Join("\n", unprotected)),
                Strings.Get("UnprotectedLocationTitle"), MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (answer != DialogResult.Yes)
                return false;

            Installer.AcceptUnprotectedLocation(directory);
            return true;
        }

        private static bool IsUnprotected(string path)
        {
            try
            {
                return FileSystemTrust.IsWritableByNonAdministrators(path);
            }
            catch
            {
                return true;
            }
        }
    }
}
