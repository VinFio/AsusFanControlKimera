using System;
using System.Configuration;
using AsusFanControlKimera.Diagnostics;

namespace AsusFanControlKimera.Properties
{
    internal sealed class Settings : ApplicationSettingsBase
    {
        private static readonly Settings instance = (Settings)Synchronized(new Settings());
        private static readonly object MigrationSync = new object();
        private bool migrationAttempted;
        private bool migrationFailed;
        private bool saveSkipLogged;
        private string migrationErrorMessage;

        internal static Settings Default { get { return instance; } }

        internal bool MigrationFailed
        {
            get
            {
                lock (MigrationSync)
                    return migrationFailed;
            }
        }

        internal string MigrationErrorMessage
        {
            get
            {
                lock (MigrationSync)
                    return migrationErrorMessage;
            }
        }

        internal bool EnsureMigrated()
        {
            return EnsureMigratedCore(Upgrade, base.Save);
        }

        internal bool EnsureMigratedCore(Action upgradeAction, Action saveAction)
        {
            lock (MigrationSync)
            {
                if (migrationAttempted)
                    return !migrationFailed;

                migrationAttempted = true;
                if (!UpgradeRequired)
                    return true;

                try
                {
                    upgradeAction();
                }
                catch (Exception ex)
                {
                    migrationFailed = true;
                    migrationErrorMessage = ex.Message;
                    DiagnosticLogger.LogStartup("ERROR",
                        "Settings upgrade failed; writes suspended to preserve existing settings and allow retry on next startup: " + ex);
                    return false;
                }

                try
                {
                    UpgradeRequired = false;
                    saveAction();
                    return true;
                }
                catch (Exception ex)
                {
                    UpgradeRequired = true;
                    migrationFailed = true;
                    migrationErrorMessage = ex.Message;
                    DiagnosticLogger.LogStartup("ERROR",
                        "Settings upgrade succeeded but saving migrated state failed; writes suspended to allow retry on next startup: " + ex);
                    return false;
                }
            }
        }

        public override void Save()
        {
            SaveCore(base.Save);
        }

        internal bool SaveCore(Action saveAction)
        {
            lock (MigrationSync)
            {
                if (migrationFailed)
                {
                    if (!saveSkipLogged)
                    {
                        saveSkipLogged = true;
                        DiagnosticLogger.LogStartup("WARNING",
                            "Skipped Settings.Save() because settings migration failed during this startup.");
                    }
                    return false;
                }
            }
            saveAction();
            return true;
        }

        [UserScopedSetting, DefaultSettingValue("System")]
        public string Mode { get { return (string)this["Mode"]; } set { this["Mode"] = value; } }

        [UserScopedSetting, DefaultSettingValue("70")]
        public int ManualSpeed { get { return (int)this["ManualSpeed"]; } set { this["ManualSpeed"] = value; } }

        [UserScopedSetting, DefaultSettingValue("True")]
        public bool SafeLimits { get { return (bool)this["SafeLimits"]; } set { this["SafeLimits"] = value; } }

        [UserScopedSetting, DefaultSettingValue("True")]
        public bool ReleaseOnExit { get { return (bool)this["ReleaseOnExit"]; } set { this["ReleaseOnExit"] = value; } }

        [UserScopedSetting, DefaultSettingValue("True")]
        public bool MinimizeToTray { get { return (bool)this["MinimizeToTray"]; } set { this["MinimizeToTray"] = value; } }

        [UserScopedSetting, DefaultSettingValue("False")]
        public bool StartMinimized { get { return (bool)this["StartMinimized"]; } set { this["StartMinimized"] = value; } }

        [UserScopedSetting, DefaultSettingValue("3")]
        public int Hysteresis { get { return (int)this["Hysteresis"]; } set { this["Hysteresis"] = value; } }

        [UserScopedSetting, DefaultSettingValue("2000")]
        public int RefreshInterval { get { return (int)this["RefreshInterval"]; } set { this["RefreshInterval"] = value; } }

        [UserScopedSetting, DefaultSettingValue(FanCurveDefault)]
        public string Curve { get { return (string)this["Curve"]; } set { this["Curve"] = value; } }

        [UserScopedSetting, DefaultSettingValue("")]
        public string CurveProfiles
        {
            get { return (string)this["CurveProfiles"]; }
            set { this["CurveProfiles"] = value; }
        }

        [UserScopedSetting, DefaultSettingValue("")]
        public string ActiveCurveProfile
        {
            get { return (string)this["ActiveCurveProfile"]; }
            set { this["ActiveCurveProfile"] = value; }
        }

        [UserScopedSetting, NoSettingsVersionUpgrade, DefaultSettingValue("True")]
        public bool UpgradeRequired
        {
            get { return (bool)this["UpgradeRequired"]; }
            set { this["UpgradeRequired"] = value; }
        }

        [UserScopedSetting, DefaultSettingValue("")]
        public string InteractiveUserSid
        {
            get { return (string)this["InteractiveUserSid"]; }
            set { this["InteractiveUserSid"] = value; }
        }

        [UserScopedSetting, DefaultSettingValue("False")]
        public bool DebugEnabled
        {
            get { return (bool)this["DebugEnabled"]; }
            set { this["DebugEnabled"] = value; }
        }

        [UserScopedSetting, DefaultSettingValue("Black")]
        public string TrayIconStyle { get { return (string)this["TrayIconStyle"]; } set { this["TrayIconStyle"] = value; } }

        [UserScopedSetting, DefaultSettingValue("")]
        public string Language
        {
            get { return (string)this["Language"]; }
            set { this["Language"] = value; }
        }

        private const string FanCurveDefault = "20,40-50,40-60,50-70,65-80,80-90,95-100,100";
    }
}
