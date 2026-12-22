using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;

namespace AsusFanControlKimera.Localization
{
    internal static partial class Strings
    {
        internal const string Italian = "it";
        internal const string English = "en";
        internal const string Russian = "ru";

        private static readonly IDictionary<string, string> ItalianStrings =
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "AlreadyRunning", "AsusFanControlKimera è già in esecuzione." },
                { "ErrorTitle", "Errore Kimera" },
                { "ElevationRequired", "Sono necessari i privilegi elevati.\n\n{0}" },
                { "PsExecMissingText", "PsExec.exe di Microsoft Sysinternals non è stato trovato oppure non ha una firma digitale Microsoft valida.\n\nKimera deve essere eseguito come account SYSTEM tramite PsExec. Avvia Kimera e scegli Installa: PsExec verrà copiato o scaricato dal sito Microsoft. In alternativa copia PsExec.exe accanto a Kimera." },
                { "PsExecMissingTitle", "Kimera - PsExec mancante" },
                { "LaunchSystemFailed", "Impossibile avviare Kimera come SYSTEM.\n\n{0}" },
                { "Options", "Opzioni" },
                { "TrayIconStyle", "Icona nell’area di notifica" },
                { "TrayIconBlack", "Originale nera" },
                { "TrayIconWhite", "Bianca" },
                { "TrayIconOutlined", "Bianca con bordo scuro" },
                { "SafeLimits", "Limiti sicuri (minimo 40%, massimo 99%)" },
                { "ReleaseOnExit", "Rilascia il controllo ventole all'uscita" },
                { "MinimizeToTray", "Riduci nell'area di notifica" },
                { "StartMinimized", "Avvia ridotto nell'area di notifica" },
                { "StartWithWindows", "Avvia con Windows" },
                { "Debug", "Debug" },
                { "ResetSettings", "Ripristina impostazioni" },
                { "Language", "Lingua" },
                { "Italian", "Italiano" },
                { "English", "Inglese" },
                { "Russian", "Russo" },
                { "Help", "Aiuto" },
                { "About", "Informazioni" },
                { "ControlMode", "Modalità di controllo" },
                { "AsusSystemDisabled", "Sistema ASUS (controllo disattivato)" },
                { "Manual", "Manuale" },
                { "TemperatureCurve", "Curva temperatura" },
                { "ManualSpeed", "Velocità manuale" },
                { "HardwareStatus", "Stato hardware" },
                { "CpuLabel", "CPU:" },
                { "FansLabel", "Ventole:" },
                { "Refresh", "Aggiorna" },
                { "CurveHelp", "Curva ventole — doppio clic aggiunge, trascina sposta, clic destro elimina" },
                { "CurveProfile", "Profilo:" },
                { "SaveProfile", "Salva" },
                { "SaveProfileAs", "Salva come…" },
                { "RenameProfile", "Rinomina" },
                { "DeleteProfile", "Elimina" },
                { "CurrentCurve", "Curva corrente" },
                { "Apply", "Applica" },
                { "Default", "Predefinita" },
                { "Hysteresis", "Isteresi °C" },
                { "Interval", "Intervallo ms" },
                { "CurveTemperatureAxis", "Temperatura °C" },
                { "TrayOpen", "Apri" },
                { "TrayAsusSystem", "Sistema ASUS" },
                { "TrayTemperatureCurve", "Curva di temperatura" },
                { "TrayExit", "Esci" },
                { "LanguageChanged", "Lingua dell'interfaccia impostata su Italiano." },
                { "EngineWaiting", "Motore inizializzato; attendo che la tabella hardware ASUS sia pronta…" },
                { "HardwareUnavailable", "Hardware non disponibile: {0}" },
                { "HardwareInitFailedText", "Impossibile inizializzare AsusWinIO64.\n\n{0}\n\nAvvia l'applicazione come amministratore e verifica che il modello ASUS sia supportato." },
                { "HardwareUnavailableTitle", "Kimera - hardware non disponibile" },
                { "HardwareReady", "Hardware pronto: {0} ventola/e rilevata/e." },
                { "HardwareNotReady", "Hardware non pronto: {0}" },
                { "HardwareNotReadyText", "{0}\n\nChiudi eventuali altre applicazioni di controllo ASUS e riprova." },
                { "FansNotDetectedTitle", "Kimera - ventole non rilevate" },
                { "SystemControlReleased", "Controllo rilasciato al sistema ASUS." },
                { "CurveWaiting", "Curva attiva; in attesa della temperatura." },
                { "ManualStatus", "Modalità manuale: {0}% PWM." },
                { "CommandSent", "{0} Comando inviato a {1} ventola/e (duty {2}/255)." },
                { "TraySystem", "Kimera - Sistema ASUS" },
                { "FanControlError", "Errore controllo ventole: {0}" },
                { "ZeroRpmReason", "Una ventola ha restituito 0 RPM per tre letture consecutive." },
                { "InvalidTemperatureStatus", "Temperatura ASUS non valida ({0} °C), tentativo {1}/2: curva sospesa." },
                { "InvalidTemperatureReason", "Il sensore ASUS ha restituito due temperature non valide consecutive." },
                { "CurveStatus", "Curva: {0} °C → {1}% PWM." },
                { "HardwareReadError", "Errore lettura hardware ({0}/3): {1}" },
                { "HardwareReadReason", "Tre letture hardware consecutive sono fallite." },
                { "InvalidCurveTitle", "Curva non valida" },
                { "SaveProfileAsTitle", "Salva profilo curva" },
                { "RenameProfileTitle", "Rinomina profilo curva" },
                { "ProfileNamePrompt", "Nome del profilo:" },
                { "InvalidProfileName", "Inserisci un nome non vuoto di massimo {0} caratteri." },
                { "InvalidProfileTitle", "Nome profilo non valido" },
                { "DuplicateProfileName", "Esiste già un profilo chiamato \"{0}\"." },
                { "DeleteProfilePrompt", "Eliminare il profilo \"{0}\"? La curva corrente non verrà modificata." },
                { "DeleteProfileTitle", "Elimina profilo curva" },
                { "UnsavedCurrentCurvePrompt", "La curva corrente non è salvata in un profilo. Salvarla prima di caricare il profilo selezionato?" },
                { "UnsavedProfilePrompt", "Il profilo \"{0}\" contiene modifiche non salvate. Salvarle prima di cambiare profilo?" },
                { "UnsavedProfileTitle", "Modifiche al profilo" },
                { "ProfileSavedStatus", "Profilo curva \"{0}\" salvato." },
                { "ProfileDeletedStatus", "Profilo curva \"{0}\" eliminato; la curva corrente è rimasta attiva." },
                { "OK", "OK" },
                { "Cancel", "Annulla" },
                { "UnsafeLimitsText", "Disattivando i limiti sicuri sarà possibile comandare le ventole fino all'1%. Valori troppo bassi possono arrestare fisicamente una ventola.\n\nContinuare?" },
                { "UnsafeLimitsTitle", "Kimera - impostazione potenzialmente pericolosa" },
                { "ReleaseDisabledText", "Disattivando questa opzione, la chiusura normale di Kimera non restituirà il controllo delle ventole al firmware ASUS. L'ultimo test mode/PWM può rimanere attivo dopo l'uscita.\n\nContinuare?" },
                { "ReleaseDisabledTitle", "Kimera - controllo ventole attivo dopo l'uscita" },
                { "InteractiveProfileUnavailable", "Il profilo dell'utente interattivo non è disponibile." },
                { "StartupChangeFailed", "Impossibile modificare l'avvio automatico:\n{0}" },
                { "DebugEnabled", "Debug attivo: {0}" },
                { "DebugDisabled", "Debug disattivato." },
                { "ResetPrompt", "Ripristinare tutte le impostazioni?" },
                { "AboutText", "Asus Fan Control Kimera\nVersione {0}\n\nMotore compatibile con AsusFanControl.\nUI e gestione curva reimplementate." },
                { "FailSafeReleasedStatus", "FAIL-SAFE: controllo restituito al firmware ASUS. {0}" },
                { "FailSafeUnconfirmedStatus", "FAIL-SAFE: rilascio al firmware non confermato. {0}" },
                { "Snapshot", "temperatura={0} °C; {1}; PWM={2}%; duty={3}/255" },
                { "UnexpectedError", "Errore imprevisto: {0}" },
                { "FailSafeTitle", "Kimera - FAIL-SAFE attivato" },
                { "FailSafeReleased", "Controllo restituito al firmware ASUS" },
                { "FailSafeUnconfirmed", "ATTENZIONE: rilascio al firmware non confermato" },
                { "FailSafeDetails", "Ora: {0:yyyy-MM-dd HH:mm:ss}\r\n\r\nCausa: {1}\r\n\r\nVentola/e coinvolta/e: {2}\r\n\r\nUltimi valori: {3}\r\n\r\nRilascio al firmware: {4}" },
                { "Succeeded", "RIUSCITO" },
                { "NotConfirmed", "NON CONFERMATO" },
                { "Acknowledge", "Ho compreso" },
                { "OpenLog", "Apri registro" },
                { "OpenLogFailed", "Impossibile aprire il registro" },
                { "CurveEmpty", "La curva non può essere vuota." },
                { "CurveFormat", "Formato curva non valido. Usa temperatura,percentuale separati da trattini." },
                { "CurveTemperatureRange", "Le temperature devono essere comprese tra 20 e 105 °C." },
                { "CurveSpeedRange", "Le velocità devono essere comprese tra 1 e 100%." },
                { "CurveMinimumPoints", "La curva deve contenere almeno due punti." },
                { "CurveDuplicateTemperature", "Ogni temperatura può comparire una sola volta." },
                { "CurveDecreasingSpeed", "La velocità non può diminuire all'aumentare della temperatura." },
                { "DriverFanCount", "Il driver ASUS non ha restituito un conteggio ventole valido (1-8) dopo 20 tentativi." },
                { "LogViewerTitle", "Kimera - registro diagnostico" },
                { "LogReadFailed", "Impossibile leggere il registro: {0}" },
                { "Close", "Chiudi" },
                { "RestartFailed", "Impostazioni ripristinate, ma non è stato possibile riavviare Kimera:\n{0}\n\nAvvialo manualmente." },
                { "UnprotectedLocationTitle", "Kimera - cartella non protetta" },
                { "UnprotectedLocationText", "Kimera viene eseguito come SYSTEM, ma questi percorsi possono essere modificati anche da account non amministratori:\n\n{0}\n\nUn programma eseguito senza privilegi potrebbe sostituire questi file e ottenere il controllo completo del PC. Per evitarlo installa Kimera dal menu Opzioni > Installa in Program Files.\n\nAvviare comunque da questa posizione? La scelta verrà ricordata per questa cartella." },
                { "InstallTitle", "Installazione di Kimera" },
                { "InstallPrompt", "Kimera non è installato.\n\nKimera viene eseguito come SYSTEM: per farlo in sicurezza deve trovarsi in una cartella che solo gli amministratori possono modificare. Installarlo in:\n{0}\n\nVerrà creato un collegamento nel menu Start. Se PsExec non è presente, ne verrà proposto il download dal sito Microsoft.\n\nCon \"Esegui da qui\" Kimera funziona dalla cartella attuale, meno protetta, e questa domanda non verrà più mostrata per questa cartella." },
                { "UpdatePrompt", "In {1} è installata la versione {0} di Kimera.\n\nAggiornarla alla versione {2}? Kimera verrà chiuso, restituendo le ventole al firmware, e riavviato. Impostazioni, profili e avvio automatico vengono mantenuti." },
                { "InstalledPrompt", "Kimera {0} è già installato in:\n{1}\n\nAvviare la versione installata?" },
                { "InstallFromMenuPrompt", "Installare Kimera in:\n{0}\n\nKimera verrà chiuso, restituendo le ventole al firmware, e riavviato dalla nuova posizione. Impostazioni e profili vengono mantenuti." },
                { "InstallButton", "Installa" },
                { "UpdateButton", "Aggiorna" },
                { "RunInstalledButton", "Avvia installata" },
                { "RunHereButton", "Esegui da qui" },
                { "InstallMenu", "Installa in Program Files…" },
                { "InstallFailed", "Installazione non riuscita:\n{0}" },
                { "InstallMissingFile", "File mancante accanto all'eseguibile: {0}" },
                { "InstallFolderUnprotected", "La cartella o il file {0} può essere modificato da account non amministratori e non è stato possibile correggerne i permessi." },
                { "CloseRunningPrompt", "Kimera è ancora in esecuzione e non può essere aggiornato.\n\nChiudilo dall'icona nell'area di notifica (Esci), quindi premi Riprova." },
                { "PsExecDownloadPrompt", "PsExec.exe di Microsoft Sysinternals serve per eseguire Kimera come SYSTEM, ma non è stato trovato.\n\nScaricarlo ora dal sito ufficiale Microsoft?\n{0}\n\nPsExec è soggetto alla licenza Microsoft Sysinternals. Prima dell'uso ne verrà verificata la firma digitale Microsoft." },
                { "PsExecDownloadFailed", "Impossibile preparare PsExec:\n{0}" },
                { "PsExecInvalidSignature", "Il file scaricato da {0} non ha una firma digitale Microsoft valida ed è stato eliminato." },
                { "UninstallMenu", "Disinstalla Kimera…" },
                { "UninstallTitle", "Disinstalla Kimera" },
                { "UninstallPrompt", "Disinstallare Kimera?\n\nIl controllo delle ventole verrà restituito al firmware ASUS. Verranno rimossi l'avvio automatico, il collegamento nel menu Start e la cartella:\n{0}\n\nIl registro diagnostico in ProgramData non viene eliminato." },
                { "UninstallFailed", "Disinstallazione non completata:\n{0}" },
                { "StartupRequiresInstall", "Disponibile dopo aver installato Kimera in Program Files (menu Opzioni)." },
                { "StartupLogHint", "Log di avvio: {0}" },
                { "StartupLogUnavailable", "Log di avvio non disponibile." },
                { "LaunchSystemTimeout", "PsExec non ha risposto entro {0} secondi durante l'avvio di Kimera come SYSTEM.{1}\n\n{2}" },
                { "LaunchSystemUnconfirmed", "Impossibile confermare l'inizializzazione di Kimera come SYSTEM entro {0} secondi.\n\nCodice uscita PsExec: {1}{2}\n\n{3}" },
                { "LaunchSystemOutputDetails", "\n\nDettagli PsExec:\n{0}" },
                { "LaunchSystemHandshakeFailed", "Impossibile creare gli eventi di verifica per l'avvio di Kimera come SYSTEM.\n\n{0}\n\n{1}" },
                { "StartupFailedText", "Si è verificato un errore imprevisto durante l'avvio di Kimera.\n\n{0}\n\n{1}" },
                { "SettingsMigrationFailed", "Impossibile migrare le impostazioni precedenti.\n\n{0}\n\nIl salvataggio delle impostazioni è stato sospeso per proteggere configurazioni, profili e curve esistenti. La migrazione verrà ritentata al prossimo avvio.\n\n{1}" }
            };

        private static readonly IDictionary<string, string> EnglishStrings =
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "AlreadyRunning", "AsusFanControlKimera is already running." },
                { "ErrorTitle", "Kimera Error" },
                { "ElevationRequired", "Elevated privileges are required.\n\n{0}" },
                { "PsExecMissingText", "Microsoft Sysinternals PsExec.exe was not found or does not have a valid Microsoft digital signature.\n\nKimera must run under the SYSTEM account through PsExec. Start Kimera and choose Install: PsExec will be copied or downloaded from the Microsoft website. Alternatively, copy PsExec.exe next to Kimera." },
                { "PsExecMissingTitle", "Kimera - PsExec missing" },
                { "LaunchSystemFailed", "Kimera could not be started as SYSTEM.\n\n{0}" },
                { "Options", "Options" },
                { "TrayIconStyle", "Tray icon" },
                { "TrayIconBlack", "Original black" },
                { "TrayIconWhite", "White" },
                { "TrayIconOutlined", "White with dark outline" },
                { "SafeLimits", "Safe limits (minimum 40%, maximum 99%)" },
                { "ReleaseOnExit", "Release fan control on exit" },
                { "MinimizeToTray", "Minimize to notification area" },
                { "StartMinimized", "Start minimized in notification area" },
                { "StartWithWindows", "Start with Windows" },
                { "Debug", "Debug" },
                { "ResetSettings", "Reset settings" },
                { "Language", "Language" },
                { "Italian", "Italian" },
                { "English", "English" },
                { "Russian", "Russian" },
                { "Help", "Help" },
                { "About", "About" },
                { "ControlMode", "Control mode" },
                { "AsusSystemDisabled", "ASUS System (control disabled)" },
                { "Manual", "Manual" },
                { "TemperatureCurve", "Temperature curve" },
                { "ManualSpeed", "Manual speed" },
                { "HardwareStatus", "Hardware status" },
                { "CpuLabel", "CPU:" },
                { "FansLabel", "Fans:" },
                { "Refresh", "Refresh" },
                { "CurveHelp", "Fan curve — double-click to add, drag to move, right-click to delete" },
                { "CurveProfile", "Profile:" },
                { "SaveProfile", "Save" },
                { "SaveProfileAs", "Save as…" },
                { "RenameProfile", "Rename" },
                { "DeleteProfile", "Delete" },
                { "CurrentCurve", "Current curve" },
                { "Apply", "Apply" },
                { "Default", "Default" },
                { "Hysteresis", "Hysteresis °C" },
                { "Interval", "Interval ms" },
                { "CurveTemperatureAxis", "Temperature °C" },
                { "TrayOpen", "Open" },
                { "TrayAsusSystem", "ASUS System" },
                { "TrayTemperatureCurve", "Temperature curve" },
                { "TrayExit", "Exit" },
                { "LanguageChanged", "Interface language set to English." },
                { "EngineWaiting", "Engine initialized; waiting for the ASUS hardware table to become ready…" },
                { "HardwareUnavailable", "Hardware unavailable: {0}" },
                { "HardwareInitFailedText", "AsusWinIO64 could not be initialized.\n\n{0}\n\nRun the application as administrator and verify that your ASUS model is supported." },
                { "HardwareUnavailableTitle", "Kimera - hardware unavailable" },
                { "HardwareReady", "Hardware ready: {0} fan(s) detected." },
                { "HardwareNotReady", "Hardware not ready: {0}" },
                { "HardwareNotReadyText", "{0}\n\nClose any other ASUS control applications and try again." },
                { "FansNotDetectedTitle", "Kimera - fans not detected" },
                { "SystemControlReleased", "Control released to the ASUS system." },
                { "CurveWaiting", "Curve active; waiting for temperature." },
                { "ManualStatus", "Manual mode: {0}% PWM." },
                { "CommandSent", "{0} Command sent to {1} fan(s) (duty {2}/255)." },
                { "TraySystem", "Kimera - ASUS System" },
                { "FanControlError", "Fan control error: {0}" },
                { "ZeroRpmReason", "A fan returned 0 RPM for three consecutive readings." },
                { "InvalidTemperatureStatus", "Invalid ASUS temperature ({0} °C), attempt {1}/2: curve suspended." },
                { "InvalidTemperatureReason", "The ASUS sensor returned two consecutive invalid temperatures." },
                { "CurveStatus", "Curve: {0} °C → {1}% PWM." },
                { "HardwareReadError", "Hardware read error ({0}/3): {1}" },
                { "HardwareReadReason", "Three consecutive hardware readings failed." },
                { "InvalidCurveTitle", "Invalid curve" },
                { "SaveProfileAsTitle", "Save curve profile" },
                { "RenameProfileTitle", "Rename curve profile" },
                { "ProfileNamePrompt", "Profile name:" },
                { "InvalidProfileName", "Enter a non-empty name containing at most {0} characters." },
                { "InvalidProfileTitle", "Invalid profile name" },
                { "DuplicateProfileName", "A profile named \"{0}\" already exists." },
                { "DeleteProfilePrompt", "Delete profile \"{0}\"? The current curve will not be changed." },
                { "DeleteProfileTitle", "Delete curve profile" },
                { "UnsavedCurrentCurvePrompt", "The current curve has not been saved as a profile. Save it before loading the selected profile?" },
                { "UnsavedProfilePrompt", "Profile \"{0}\" contains unsaved changes. Save them before switching profiles?" },
                { "UnsavedProfileTitle", "Profile changes" },
                { "ProfileSavedStatus", "Curve profile \"{0}\" saved." },
                { "ProfileDeletedStatus", "Curve profile \"{0}\" deleted; the current curve remains active." },
                { "OK", "OK" },
                { "Cancel", "Cancel" },
                { "UnsafeLimitsText", "Disabling safe limits will allow the fans to be set as low as 1%. Values that are too low can physically stop a fan.\n\nContinue?" },
                { "UnsafeLimitsTitle", "Kimera - potentially dangerous setting" },
                { "ReleaseDisabledText", "If this option is disabled, closing Kimera normally will not return fan control to the ASUS firmware. The last test mode/PWM value may remain active after exit.\n\nContinue?" },
                { "ReleaseDisabledTitle", "Kimera - fan control active after exit" },
                { "InteractiveProfileUnavailable", "The interactive user's profile is unavailable." },
                { "StartupChangeFailed", "Unable to change automatic startup:\n{0}" },
                { "DebugEnabled", "Debug enabled: {0}" },
                { "DebugDisabled", "Debug disabled." },
                { "ResetPrompt", "Reset all settings?" },
                { "AboutText", "Asus Fan Control Kimera\nVersion {0}\n\nEngine compatible with AsusFanControl.\nUI and curve management reimplemented." },
                { "FailSafeReleasedStatus", "FAIL-SAFE: control returned to the ASUS firmware. {0}" },
                { "FailSafeUnconfirmedStatus", "FAIL-SAFE: release to firmware was not confirmed. {0}" },
                { "Snapshot", "temperature={0} °C; {1}; PWM={2}%; duty={3}/255" },
                { "UnexpectedError", "Unexpected error: {0}" },
                { "FailSafeTitle", "Kimera - FAIL-SAFE activated" },
                { "FailSafeReleased", "Control returned to the ASUS firmware" },
                { "FailSafeUnconfirmed", "WARNING: release to firmware was not confirmed" },
                { "FailSafeDetails", "Time: {0:yyyy-MM-dd HH:mm:ss}\r\n\r\nCause: {1}\r\n\r\nAffected fan(s): {2}\r\n\r\nLatest values: {3}\r\n\r\nFirmware release: {4}" },
                { "Succeeded", "SUCCEEDED" },
                { "NotConfirmed", "NOT CONFIRMED" },
                { "Acknowledge", "I understand" },
                { "OpenLog", "Open log" },
                { "OpenLogFailed", "Unable to open the log" },
                { "CurveEmpty", "The curve cannot be empty." },
                { "CurveFormat", "Invalid curve format. Use temperature,percentage pairs separated by hyphens." },
                { "CurveTemperatureRange", "Temperatures must be between 20 and 105 °C." },
                { "CurveSpeedRange", "Speeds must be between 1 and 100%." },
                { "CurveMinimumPoints", "The curve must contain at least two points." },
                { "CurveDuplicateTemperature", "Each temperature may appear only once." },
                { "CurveDecreasingSpeed", "Speed cannot decrease as temperature increases." },
                { "DriverFanCount", "The ASUS driver did not return a valid fan count (1-8) after 20 attempts." },
                { "LogViewerTitle", "Kimera - diagnostic log" },
                { "LogReadFailed", "Unable to read the log: {0}" },
                { "Close", "Close" },
                { "RestartFailed", "Settings were reset, but Kimera could not be restarted:\n{0}\n\nPlease start it manually." },
                { "UnprotectedLocationTitle", "Kimera - unprotected folder" },
                { "UnprotectedLocationText", "Kimera runs as SYSTEM, but these paths can also be modified by non-administrator accounts:\n\n{0}\n\nA program running without privileges could replace these files and take full control of the PC. To avoid this, install Kimera from Options > Install to Program Files.\n\nStart anyway from this location? Your choice will be remembered for this folder." },
                { "InstallTitle", "Kimera setup" },
                { "InstallPrompt", "Kimera is not installed.\n\nKimera runs as SYSTEM: to do so safely, it must be in a folder that only administrators can modify. Install it to:\n{0}\n\nA Start menu shortcut will be created. If PsExec is missing, you will be offered a download from the Microsoft website.\n\nWith \"Run from here\" Kimera runs from the current, less protected folder, and this question will no longer be shown for this folder." },
                { "UpdatePrompt", "Kimera version {0} is installed in {1}.\n\nUpdate it to version {2}? Kimera will be closed, returning the fans to the firmware, and restarted. Settings, profiles, and automatic startup are kept." },
                { "InstalledPrompt", "Kimera {0} is already installed in:\n{1}\n\nStart the installed version?" },
                { "InstallFromMenuPrompt", "Install Kimera to:\n{0}\n\nKimera will be closed, returning the fans to the firmware, and restarted from the new location. Settings and profiles are kept." },
                { "InstallButton", "Install" },
                { "UpdateButton", "Update" },
                { "RunInstalledButton", "Start installed" },
                { "RunHereButton", "Run from here" },
                { "InstallMenu", "Install to Program Files…" },
                { "InstallFailed", "Installation failed:\n{0}" },
                { "InstallMissingFile", "File missing next to the executable: {0}" },
                { "InstallFolderUnprotected", "The folder or file {0} can be modified by non-administrator accounts and its permissions could not be corrected." },
                { "CloseRunningPrompt", "Kimera is still running and cannot be updated.\n\nClose it from the notification area icon (Exit), then press Retry." },
                { "PsExecDownloadPrompt", "Microsoft Sysinternals PsExec.exe is required to run Kimera as SYSTEM, but it was not found.\n\nDownload it now from the official Microsoft website?\n{0}\n\nPsExec is subject to the Microsoft Sysinternals license. Its Microsoft digital signature will be verified before use." },
                { "PsExecDownloadFailed", "Unable to prepare PsExec:\n{0}" },
                { "PsExecInvalidSignature", "The file downloaded from {0} does not have a valid Microsoft digital signature and has been deleted." },
                { "UninstallMenu", "Uninstall Kimera…" },
                { "UninstallTitle", "Uninstall Kimera" },
                { "UninstallPrompt", "Uninstall Kimera?\n\nFan control will be returned to the ASUS firmware. Automatic startup, the Start menu shortcut, and this folder will be removed:\n{0}\n\nThe diagnostic log in ProgramData is not deleted." },
                { "UninstallFailed", "Uninstallation not completed:\n{0}" },
                { "StartupRequiresInstall", "Available after installing Kimera to Program Files (Options menu)." },
                { "StartupLogHint", "Startup log: {0}" },
                { "StartupLogUnavailable", "Startup log unavailable." },
                { "LaunchSystemTimeout", "PsExec did not respond within {0} seconds while starting Kimera as SYSTEM.{1}\n\n{2}" },
                { "LaunchSystemUnconfirmed", "Kimera could not confirm SYSTEM initialization within {0} seconds.\n\nPsExec exit code: {1}{2}\n\n{3}" },
                { "LaunchSystemOutputDetails", "\n\nPsExec details:\n{0}" },
                { "LaunchSystemHandshakeFailed", "Unable to create startup verification events for launching Kimera as SYSTEM.\n\n{0}\n\n{1}" },
                { "StartupFailedText", "An unexpected error occurred while starting Kimera.\n\n{0}\n\n{1}" },
                { "SettingsMigrationFailed", "Unable to migrate previous settings.\n\n{0}\n\nSaving settings has been suspended to protect existing settings, profiles, and fan curves. Migration will be retried at the next startup.\n\n{1}" }
            };

        private static readonly string InitialWindowsUiCultureName = CaptureWindowsUiCultureName();
        private static string currentLanguage = English;

        internal static string CurrentLanguage { get { return currentLanguage; } }
        internal static string WindowsUiCultureName { get { return InitialWindowsUiCultureName; } }

        internal static string NormalizeLanguage(string language)
        {
            if (string.IsNullOrWhiteSpace(language))
                return null;
            string trimmed = language.Trim();
            if (string.Equals(trimmed, Italian, StringComparison.OrdinalIgnoreCase))
                return Italian;
            if (string.Equals(trimmed, English, StringComparison.OrdinalIgnoreCase))
                return English;
            if (string.Equals(trimmed, Russian, StringComparison.OrdinalIgnoreCase))
                return Russian;
            return null;
        }

        internal static string MapCultureLanguage(string cultureName)
        {
            if (string.IsNullOrWhiteSpace(cultureName))
                return English;
            string trimmed = cultureName.Trim();
            if (string.Equals(trimmed, Italian, StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("it-", StringComparison.OrdinalIgnoreCase))
                return Italian;
            if (string.Equals(trimmed, Russian, StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("ru-", StringComparison.OrdinalIgnoreCase))
                return Russian;
            return English;
        }

        internal static string DetectWindowsLanguage()
        {
            try
            {
                return MapCultureLanguage(InitialWindowsUiCultureName);
            }
            catch
            {
                return English;
            }
        }

        private static string CaptureWindowsUiCultureName()
        {
            try
            {
                CultureInfo uiCulture = CultureInfo.CurrentUICulture;
                return uiCulture == null ? string.Empty : uiCulture.Name;
            }
            catch
            {
                return string.Empty;
            }
        }

        internal static void SetLanguage(string language)
        {
            currentLanguage = NormalizeLanguage(language) ?? English;
            CultureInfo uiCulture = CultureInfo.GetCultureInfo(currentLanguage);
            Thread.CurrentThread.CurrentUICulture = uiCulture;
            CultureInfo.DefaultThreadCurrentUICulture = uiCulture;
        }

        internal static string Get(string key)
        {
            string value;
            IDictionary<string, string> selected = currentLanguage == English
                ? EnglishStrings
                : currentLanguage == Russian ? RussianStrings : ItalianStrings;
            if (selected.TryGetValue(key, out value))
                return value;
            if (EnglishStrings.TryGetValue(key, out value))
                return value;
            if (ItalianStrings.TryGetValue(key, out value))
                return value;
            return key;
        }

        internal static string Format(string key, params object[] arguments)
        {
            return string.Format(CultureInfo.CurrentCulture, Get(key), arguments);
        }
    }
}
