using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using AsusFanControlKimera.Security;
using Microsoft.Win32.SafeHandles;

namespace AsusFanControlKimera.Diagnostics
{
    internal static class DiagnosticLogger
    {
        private const long MaximumBytes = 1024L * 1024L;
        private const long RetainedBytes = 768L * 1024L;
        private const int WriteRetryCount = 5;
        private const int WriteRetryDelayMs = 20;
        private const int LogMutexTimeoutMs = 2000;
        private const string GlobalStartupLogMutexName = @"Global\AsusFanControlKimera.StartupLog";
        private const string GlobalDebugLogMutexName = @"Global\AsusFanControlKimera.DebugLog";
        private const string LocalStartupLogMutexName = @"Local\AsusFanControlKimera.StartupLog";
        private const AccessControlSections OwnerAndAccess =
            AccessControlSections.Owner | AccessControlSections.Access;
        private static readonly object Sync = new object();
        private static readonly HashSet<string> VerifiedPaths =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);
        private static bool enabled;
        private static string activeStartupLogPath;

        internal static string LogPath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    "AsusFanControlKimera",
                    "kimera-debug.log");
            }
        }

        internal static string StartupLogPath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    "AsusFanControlKimera",
                    "kimera-startup.log");
            }
        }

        internal static string UserStartupLogPath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "AsusFanControlKimera",
                    "kimera-startup.log");
            }
        }

        internal static bool HasWrittenStartupLog
        {
            get
            {
                lock (Sync)
                    return !string.IsNullOrEmpty(activeStartupLogPath);
            }
        }

        internal static string ActiveStartupLogPath
        {
            get
            {
                lock (Sync)
                    return string.IsNullOrEmpty(activeStartupLogPath) ? StartupLogPath : activeStartupLogPath;
            }
        }

        internal static bool Enabled { get { return enabled; } }

        internal static void Configure(bool value)
        {
            lock (Sync)
            {
                enabled = value;
                if (enabled)
                    WriteCore("DEBUG", "Registro diagnostico abilitato.");
            }
        }

        internal static void Log(string eventType, string message)
        {
            lock (Sync)
            {
                if (!enabled)
                    return;
                WriteCore(eventType, message);
            }
        }

        internal static void LogStartup(string eventType, string message)
        {
            lock (Sync)
            {
                bool privileged = IsCurrentProcessPrivileged();
                if (privileged)
                {
                    // Admin/SYSTEM scrivono solo nella cartella protetta ProgramData,
                    // richiedendo il mutex cross-processo privilegiato.
                    if (TryWriteToPath(StartupLogPath, eventType, message, true,
                        true, GlobalStartupLogMutexName, true))
                    {
                        activeStartupLogPath = StartupLogPath;
                    }
                    return;
                }

                // I processi non elevati scrivono solo nel profilo utente corrente
                // con il mutex locale obbligatorio (senza indebolire ProgramData).
                if (TryWriteToPath(UserStartupLogPath, eventType, message, true,
                    false, LocalStartupLogMutexName, false))
                {
                    activeStartupLogPath = UserStartupLogPath;
                }
            }
        }

        internal static void LogSnapshot(
            string mode,
            ulong temperature,
            IList<int> fanSpeeds,
            int requestedPwm,
            int duty)
        {
            string rpm = fanSpeeds == null
                ? "-"
                : string.Join(",", fanSpeeds.Select((value, index) =>
                    string.Format(CultureInfo.InvariantCulture, "F{0}:{1}", index + 1, value)));
            Log("SNAPSHOT", string.Format(CultureInfo.InvariantCulture,
                "mode={0}; tempC={1}; rpm={2}; pwm={3}; duty={4}/255",
                mode, temperature, rpm, requestedPwm, duty));
        }

        internal static string ReadLog()
        {
            lock (Sync)
            {
                string path = LogPath;
                if (!PrepareLocation(path) || !File.Exists(path))
                    return string.Empty;
                return File.ReadAllText(path, Encoding.UTF8);
            }
        }

        private static void WriteCore(string eventType, string message)
        {
            bool privileged = IsCurrentProcessPrivileged();
            if (!privileged)
                return;
            TryWriteToPath(LogPath, eventType, message, false,
                true, GlobalDebugLogMutexName, true);
        }

        private static bool TryWriteToPath(string path, string eventType, string message,
            bool includeProcessId, bool requireProtectedAcl, string mutexName,
            bool privilegedMutex)
        {
            if (string.IsNullOrEmpty(mutexName))
                return false;

            try
            {
                bool locationReady = requireProtectedAcl
                    ? PrepareLocation(path)
                    : PrepareUserLocation(path);
                if (!locationReady)
                    return false;

                string formattedMessage = includeProcessId
                    ? string.Format(CultureInfo.InvariantCulture, "[pid={0}] {1}",
                        GetCurrentProcessId(), Sanitize(message))
                    : Sanitize(message);
                string line = string.Format(CultureInfo.InvariantCulture,
                    "{0:O} | {1} | {2}{3}",
                    DateTime.Now, eventType, formattedMessage, Environment.NewLine);
                byte[] bytes = Utf8NoBom.GetBytes(line);

                bool mutexAcquired = false;
                Mutex logMutex = null;
                try
                {
                    logMutex = TryAcquireLogMutex(mutexName, privilegedMutex, out mutexAcquired);
                    // Non scrivere né ruotare mai senza il mutex cross-processo richiesto.
                    if (!mutexAcquired)
                        return false;

                    long length = AppendWithRetry(path, bytes);
                    if (length > MaximumBytes)
                        TrimOldEntriesAtomic(path);
                    return true;
                }
                finally
                {
                    if (logMutex != null)
                    {
                        if (mutexAcquired)
                        {
                            try { logMutex.ReleaseMutex(); } catch { }
                        }
                        try { logMutex.Dispose(); } catch { }
                    }
                }
            }
            catch
            {
                // Il debug e il log di avvio non devono mai interferire con l'app.
                return false;
            }
        }

        private static Mutex TryAcquireLogMutex(string name, bool privileged, out bool acquired)
        {
            acquired = false;
            try
            {
                Mutex mutex;
                if (privileged)
                {
                    var security = new MutexSecurity();
                    security.AddAccessRule(new MutexAccessRule(FileSystemTrust.SystemSid,
                        MutexRights.FullControl, AccessControlType.Allow));
                    security.AddAccessRule(new MutexAccessRule(FileSystemTrust.AdministratorsSid,
                        MutexRights.FullControl, AccessControlType.Allow));
                    bool created;
                    mutex = new Mutex(false, name, out created, security);
                }
                else
                {
                    mutex = new Mutex(false, name);
                }

                try
                {
                    acquired = mutex.WaitOne(LogMutexTimeoutMs);
                }
                catch (AbandonedMutexException)
                {
                    acquired = true;
                }
                return mutex;
            }
            catch
            {
                return null;
            }
        }

        private static bool IsCurrentProcessPrivileged()
        {
            try
            {
                using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
                {
                    if (identity.IsSystem)
                        return true;
                    return new WindowsPrincipal(identity)
                        .IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }

        private static bool PrepareUserLocation(string path)
        {
            if (VerifiedPaths.Contains(path))
                return true;
            try
            {
                string directory = Path.GetDirectoryName(path);
                var info = new DirectoryInfo(directory);
                if (info.Exists && (info.Attributes & FileAttributes.ReparsePoint) != 0)
                    return false;
                if (!info.Exists)
                {
                    Directory.CreateDirectory(directory);
                    info.Refresh();
                }
                if ((info.Attributes & FileAttributes.ReparsePoint) != 0)
                    return false;
                if (File.Exists(path) && IsLinkedFile(path))
                    return false;

                VerifiedPaths.Add(path);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static int GetCurrentProcessId()
        {
            try
            {
                using (Process process = Process.GetCurrentProcess())
                    return process.Id;
            }
            catch
            {
                return -1;
            }
        }

        private static long AppendWithRetry(string path, byte[] bytes)
        {
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    using (var stream = new FileStream(path, FileMode.Append,
                        FileAccess.Write, FileShare.Read))
                    {
                        stream.Write(bytes, 0, bytes.Length);
                        return stream.Length;
                    }
                }
                catch (IOException)
                {
                    if (attempt >= WriteRetryCount)
                        throw;
                    Thread.Sleep(WriteRetryDelayMs);
                }
            }
        }

        // Kimera scrive come SYSTEM (e in fase di avvio come Administrators): la
        // cartella del registro deve essere modificabile solo da SYSTEM e Administrators,
        // altrimenti un utente standard potrebbe sostituire il file con un collegamento
        // verso un file di sistema.
        private static bool PrepareLocation(string path)
        {
            if (VerifiedPaths.Contains(path))
                return true;
            try
            {
                string directory = Path.GetDirectoryName(path);
                var info = new DirectoryInfo(directory);
                if (info.Exists && (info.Attributes & FileAttributes.ReparsePoint) != 0)
                {
                    // Rimuove solo la giunzione, non la cartella di destinazione.
                    Directory.Delete(directory, false);
                    info.Refresh();
                }

                SecurityIdentifier owner = GetProtectedDirectoryOwner();
                if (!info.Exists)
                    Directory.CreateDirectory(directory,
                        FileSystemTrust.CreateProtectedDirectorySecurity(owner));
                else if (FileSystemTrust.AllowsUntrustedWrite(info.GetAccessControl(OwnerAndAccess)))
                    info.SetAccessControl(
                        FileSystemTrust.CreateProtectedDirectorySecurity(owner));

                info.Refresh();
                if ((info.Attributes & FileAttributes.ReparsePoint) != 0 ||
                    FileSystemTrust.AllowsUntrustedWrite(info.GetAccessControl(OwnerAndAccess)))
                    return false;

                // Con la cartella protetta nessuno può creare nuovi collegamenti; quelli
                // preesistenti vengono rimossi (si elimina il nome, non il file di destinazione).
                if (File.Exists(path) && IsLinkedFile(path))
                    File.Delete(path);

                VerifiedPaths.Add(path);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static SecurityIdentifier GetProtectedDirectoryOwner()
        {
            using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
            {
                return identity.IsSystem
                    ? FileSystemTrust.SystemSid
                    : FileSystemTrust.AdministratorsSid;
            }
        }

        private static bool IsLinkedFile(string path)
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                return true;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete))
            {
                ByHandleFileInformation information;
                if (!GetFileInformationByHandle(stream.SafeFileHandle, out information))
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                return information.NumberOfLinks > 1;
            }
        }

        private static void TrimOldEntriesAtomic(string path)
        {
            if (!File.Exists(path) || new FileInfo(path).Length <= MaximumBytes)
                return;

            string[] lines = File.ReadAllLines(path, Encoding.UTF8);
            var retained = new List<string>();
            long bytes = 0;
            for (int index = lines.Length - 1; index >= 0; index--)
            {
                long lineBytes = Encoding.UTF8.GetByteCount(lines[index] + Environment.NewLine);
                if (bytes + lineBytes > RetainedBytes)
                    break;
                retained.Add(lines[index]);
                bytes += lineBytes;
            }
            retained.Reverse();

            string tempPath = path + ".tmp";
            try
            {
                if (File.Exists(path) && IsLinkedFile(path))
                    return;
                if (File.Exists(tempPath))
                {
                    if (IsLinkedFile(tempPath))
                        return;
                    File.Delete(tempPath);
                }

                File.WriteAllLines(tempPath, retained, Utf8NoBom);
                // Sostituzione atomica senza mai eliminare prima il file originale:
                // in caso di errore il log esistente rimane intatto.
                for (int attempt = 1; ; attempt++)
                {
                    try
                    {
                        File.Replace(tempPath, path, null);
                        return;
                    }
                    catch (IOException)
                    {
                        if (attempt >= WriteRetryCount)
                            throw;
                        Thread.Sleep(WriteRetryDelayMs);
                    }
                }
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    try { File.Delete(tempPath); } catch { }
                }
            }
        }

        private static string Sanitize(string value)
        {
            if (string.IsNullOrEmpty(value))
                return string.Empty;
            return value.Replace("\r", " ").Replace("\n", " ");
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ByHandleFileInformation
        {
            internal uint FileAttributes;
            internal System.Runtime.InteropServices.ComTypes.FILETIME CreationTime;
            internal System.Runtime.InteropServices.ComTypes.FILETIME LastAccessTime;
            internal System.Runtime.InteropServices.ComTypes.FILETIME LastWriteTime;
            internal uint VolumeSerialNumber;
            internal uint FileSizeHigh;
            internal uint FileSizeLow;
            internal uint NumberOfLinks;
            internal uint FileIndexHigh;
            internal uint FileIndexLow;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetFileInformationByHandle(
            SafeFileHandle file, out ByHandleFileInformation information);
    }
}
