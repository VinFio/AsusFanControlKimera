using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
using AsusFanControlKimera.Diagnostics;
using AsusFanControlKimera.Hardware;
using AsusFanControlKimera.Localization;
using AsusFanControlKimera.Model;
using AsusFanControlKimera.Properties;
using AsusFanControlKimera.Setup;

namespace AsusFanControlKimera.UI
{
    internal sealed class MainForm : Form
    {
        private readonly RadioButton systemMode = new RadioButton();
        private readonly RadioButton manualMode = new RadioButton();
        private readonly RadioButton curveMode = new RadioButton();
        private readonly TrackBar manualSpeed = new TrackBar();
        private readonly Label manualValue = new Label();
        private readonly Label temperatureValue = new Label();
        private readonly Label rpmValue = new Label();
        private readonly Label statusValue = new Label();
        private readonly CurveEditor curveEditor = new CurveEditor();
        private readonly TextBox curveText = new TextBox();
        private readonly ComboBox curveProfileCombo = new ComboBox();
        private readonly Button saveCurveProfileButton = new Button();
        private readonly Button saveCurveProfileAsButton = new Button();
        private readonly Button curveProfileActionsButton = new Button();
        private readonly ContextMenuStrip curveProfileActionsMenu = new ContextMenuStrip();
        private readonly ToolStripMenuItem renameCurveProfileItem = new ToolStripMenuItem();
        private readonly ToolStripMenuItem deleteCurveProfileItem = new ToolStripMenuItem();
        private readonly NumericUpDown hysteresis = new NumericUpDown();
        private readonly NumericUpDown interval = new NumericUpDown();
        private readonly ToolStripMenuItem safeLimitsItem = new ToolStripMenuItem();
        private readonly ToolStripMenuItem releaseOnExitItem = new ToolStripMenuItem();
        private readonly ToolStripMenuItem minimizeToTrayItem = new ToolStripMenuItem();
        private readonly ToolStripMenuItem startMinimizedItem = new ToolStripMenuItem();
        private readonly ToolStripMenuItem startWithWindowsItem = new ToolStripMenuItem();
        private readonly ToolStripMenuItem debugItem = new ToolStripMenuItem();
        private readonly ToolStripMenuItem installItem = new ToolStripMenuItem();
        private readonly ToolStripMenuItem uninstallItem = new ToolStripMenuItem();
        private readonly ToolStripMenuItem italianLanguageItem = new ToolStripMenuItem();
        private readonly ToolStripMenuItem englishLanguageItem = new ToolStripMenuItem();
        private readonly ToolStripMenuItem russianLanguageItem = new ToolStripMenuItem();
        private readonly ToolStripMenuItem trayIconStyleMenu = new ToolStripMenuItem();
        private readonly Icon whiteTrayIcon = LoadTrayIcon("TrayWhite.ico");
        private readonly Icon outlinedTrayIcon = LoadTrayIcon("TrayOutlined.ico");
        private readonly NotifyIcon trayIcon = new NotifyIcon();
        private readonly Bitmap trayModeIndicator = CreateTrayModeIndicator();
        private readonly Timer refreshTimer = new Timer();
        private readonly Timer startupTimer = new Timer();
        private readonly IDictionary<Control, string> localizedControls =
            new Dictionary<Control, string>();
        private readonly IDictionary<ToolStripItem, string> localizedItems =
            new Dictionary<ToolStripItem, string>();
        private AsusFanController controller;
        private List<Point> curvePoints;
        private List<CurveProfile> curveProfiles = new List<CurveProfile>();
        private string activeCurveProfileName;
        private bool updatingCurveProfileUi;
        private int lastCurveTemperature = int.MinValue;
        private int lastAppliedSpeed = -1;
        private bool loading = true;
        // Letto anche dai comandi alle ventole in background.
        private volatile bool exiting;
        private SpeedRequest pendingSpeedRequest;
        private bool speedWriterActive;
        private int inFlightSpeed = -1;
        private int speedWriteGeneration;
        private readonly Timer curveCommitTimer = new Timer();
        private bool uninstalling;
        private bool refreshInProgress;
        private bool failSafeActive;
        private int consecutiveReadFailures;
        private int consecutiveInvalidTemperatures;
        private int consecutiveZeroRpmSamples;
        private static readonly TimeSpan ZeroRpmGracePeriod = TimeSpan.FromSeconds(5);
        private DateTime zeroRpmCheckNotBefore = DateTime.MinValue;
        private ulong lastObservedTemperature;
        private bool hasObservedTemperature;
        private IList<int> lastObservedFanSpeeds = new List<int>();
        private FailSafeDialog failSafeDialog;

        internal MainForm() : this(null)
        {
        }

        internal MainForm(Action onStartupInitialized)
        {
            Text = "Asus Fan Control Kimera";
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(760, 690);
            Size = new Size(850, 735);
            Font = new Font("Segoe UI", 9F);

            try
            {
                DiagnosticLogger.LogStartup("STARTUP", "Initializing main window.");
                BuildUi();
                DiagnosticLogger.LogStartup("STARTUP", "Main window UI built.");
                LoadSettings();
                DiagnosticLogger.LogStartup("SETTINGS", string.Format(
                    "Settings loaded (mode={0}; language={1}; debug={2}).",
                    Settings.Default.Mode, Strings.CurrentLanguage, Settings.Default.DebugEnabled));

                string hardwareError = InitializeHardware();
                refreshTimer.Tick += RefreshTimerTick;
                startupTimer.Interval = 750;
                startupTimer.Tick += StartupTimerTick;
                curveCommitTimer.Interval = 400;
                curveCommitTimer.Tick += CurveCommitTimerTick;
                Shown += MainFormShown;
                FormClosing += MainFormClosing;
                Resize += MainFormResize;

                if (onStartupInitialized != null)
                    onStartupInitialized();
                if (Settings.Default.MigrationFailed)
                {
                    MessageBox.Show(
                        Strings.Format("SettingsMigrationFailed",
                            Settings.Default.MigrationErrorMessage ?? string.Empty,
                            Program.FormatStartupLogHint()),
                        Strings.Get("ErrorTitle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                if (hardwareError != null)
                {
                    MessageBox.Show(Strings.Format("HardwareInitFailedText", hardwareError),
                        Strings.Get("HardwareUnavailableTitle"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            catch
            {
                TryEmergencyReleaseHardware();
                throw;
            }
        }

        private void BuildUi()
        {
            var menu = new MenuStrip();
            var options = LocalizeItem(new ToolStripMenuItem(), "Options");
            LocalizeItem(safeLimitsItem, "SafeLimits");
            LocalizeItem(releaseOnExitItem, "ReleaseOnExit");
            LocalizeItem(minimizeToTrayItem, "MinimizeToTray");
            LocalizeItem(startMinimizedItem, "StartMinimized");
            LocalizeItem(startWithWindowsItem, "StartWithWindows");
            LocalizeItem(debugItem, "Debug");
            safeLimitsItem.CheckOnClick = releaseOnExitItem.CheckOnClick =
                minimizeToTrayItem.CheckOnClick = startMinimizedItem.CheckOnClick =
                startWithWindowsItem.CheckOnClick = true;
            debugItem.CheckOnClick = true;
            safeLimitsItem.CheckedChanged += SettingsMenuChanged;
            releaseOnExitItem.CheckedChanged += SettingsMenuChanged;
            minimizeToTrayItem.CheckedChanged += SettingsMenuChanged;
            startMinimizedItem.CheckedChanged += SettingsMenuChanged;
            startWithWindowsItem.CheckedChanged += StartWithWindowsChanged;
            debugItem.CheckedChanged += DebugChanged;
            LocalizeItem(trayIconStyleMenu, "TrayIconStyle");
            var language = LocalizeItem(new ToolStripMenuItem(), "Language");
            LocalizeItem(italianLanguageItem, "Italian");
            LocalizeItem(englishLanguageItem, "English");
            LocalizeItem(russianLanguageItem, "Russian");
            italianLanguageItem.Click += delegate { ChangeLanguage(Strings.Italian); };
            englishLanguageItem.Click += delegate { ChangeLanguage(Strings.English); };
            russianLanguageItem.Click += delegate { ChangeLanguage(Strings.Russian); };
            language.DropDownItems.AddRange(new ToolStripItem[] {
                italianLanguageItem, englishLanguageItem, russianLanguageItem
            });
            options.DropDownItems.AddRange(new ToolStripItem[] {
                safeLimitsItem, releaseOnExitItem, minimizeToTrayItem, trayIconStyleMenu,
                new ToolStripSeparator(), startMinimizedItem, startWithWindowsItem,
                new ToolStripSeparator(), language,
                new ToolStripSeparator(), debugItem,
                new ToolStripSeparator(), LocalizeItem(
                    new ToolStripMenuItem(null, null, ResetSettings), "ResetSettings"),
                new ToolStripSeparator(), installItem, uninstallItem
            });
            LocalizeItem(installItem, "InstallMenu");
            LocalizeItem(uninstallItem, "UninstallMenu");
            installItem.Click += InstallKimera;
            uninstallItem.Click += UninstallKimera;
            bool installed = Installer.IsRunningFromInstallDirectory;
            installItem.Visible = !installed;
            uninstallItem.Visible = installed;
            var help = LocalizeItem(new ToolStripMenuItem(), "Help");
            help.DropDownItems.Add(LocalizeItem(
                new ToolStripMenuItem(null, null, ShowAbout), "About"));
            menu.Items.AddRange(new ToolStripItem[] { options, help });
            MainMenuStrip = menu;
            Controls.Add(menu);

            var root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            // DockStyle.Fill occupa anche l'area sotto una MenuStrip aggiunta
            // separatamente. Riserviamo esplicitamente l'altezza del menu.
            root.Padding = new Padding(12, menu.Height + 8, 12, 12);
            root.RowCount = 4;
            root.ColumnCount = 1;
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 132));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            Controls.Add(root);
            menu.BringToFront();

            var top = new TableLayoutPanel();
            top.Dock = DockStyle.Fill;
            top.ColumnCount = 3;
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32));
            root.Controls.Add(top, 0, 0);

            var modeBox = LocalizeControl(
                new GroupBox { Dock = DockStyle.Fill }, "ControlMode");
            var modeFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Padding = new Padding(8)
            };
            LocalizeControl(systemMode, "AsusSystemDisabled");
            LocalizeControl(manualMode, "Manual");
            LocalizeControl(curveMode, "TemperatureCurve");
            systemMode.AutoSize = manualMode.AutoSize = curveMode.AutoSize = true;
            systemMode.CheckedChanged += ModeChanged;
            manualMode.CheckedChanged += ModeChanged;
            curveMode.CheckedChanged += ModeChanged;
            modeFlow.Controls.AddRange(new Control[] { systemMode, manualMode, curveMode });
            modeBox.Controls.Add(modeFlow);
            top.Controls.Add(modeBox, 0, 0);

            var manualBox = LocalizeControl(
                new GroupBox { Dock = DockStyle.Fill }, "ManualSpeed");
            manualSpeed.Minimum = 1;
            manualSpeed.Maximum = 100;
            manualSpeed.TickFrequency = 10;
            manualSpeed.Dock = DockStyle.Top;
            manualSpeed.ValueChanged += delegate
            {
                manualValue.Text = manualSpeed.Value + "%";
            };
            manualSpeed.MouseUp += delegate
            {
                if (!loading && controller != null && manualMode.Checked)
                    ApplyManual(true);
            };
            manualSpeed.KeyUp += delegate(object sender, KeyEventArgs e)
            {
                if (!loading && controller != null && manualMode.Checked &&
                    (e.KeyCode == Keys.Left || e.KeyCode == Keys.Right ||
                     e.KeyCode == Keys.PageUp || e.KeyCode == Keys.PageDown ||
                     e.KeyCode == Keys.Home || e.KeyCode == Keys.End))
                    ApplyManual(true);
            };
            manualValue.Dock = DockStyle.Bottom;
            manualValue.Height = 28;
            manualValue.TextAlign = ContentAlignment.MiddleCenter;
            manualValue.Font = new Font(Font, FontStyle.Bold);
            manualBox.Controls.Add(manualSpeed);
            manualBox.Controls.Add(manualValue);
            top.Controls.Add(manualBox, 1, 0);

            var statsBox = LocalizeControl(
                new GroupBox { Dock = DockStyle.Fill }, "HardwareStatus");
            var stats = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, Padding = new Padding(8, 4, 8, 4) };
            stats.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 68));
            stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            stats.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            stats.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            stats.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            temperatureValue.Dock = DockStyle.Fill;
            temperatureValue.AutoEllipsis = true;
            temperatureValue.TextAlign = ContentAlignment.MiddleLeft;
            rpmValue.Dock = DockStyle.Fill;
            rpmValue.AutoEllipsis = true;
            rpmValue.TextAlign = ContentAlignment.MiddleLeft;
            stats.Controls.Add(LocalizeControl(new Label
            {
                Dock = DockStyle.Fill,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft
            }, "CpuLabel"), 0, 0);
            stats.Controls.Add(temperatureValue, 1, 0);
            stats.Controls.Add(LocalizeControl(new Label
            {
                Dock = DockStyle.Fill,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft
            }, "FansLabel"), 0, 1);
            stats.Controls.Add(rpmValue, 1, 1);
            var refreshButton = LocalizeControl(new Button
            {
                AutoSize = false,
                Size = new Size(92, 28),
                Margin = new Padding(0, 3, 0, 0)
            }, "Refresh");
            refreshButton.Click += delegate { RefreshHardware(true); };
            stats.Controls.Add(refreshButton, 0, 2);
            stats.SetColumnSpan(refreshButton, 2);
            statsBox.Controls.Add(stats);
            top.Controls.Add(statsBox, 2, 0);

            var curveBox = LocalizeControl(
                new GroupBox { Dock = DockStyle.Fill }, "CurveHelp");
            var curveArea = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Padding = new Padding(6, 2, 6, 6)
            };
            curveArea.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            curveArea.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            curveArea.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var curveProfileBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(2, 5, 0, 0)
            };
            var curveProfileLabel = LocalizeControl(new Label
            {
                AutoSize = true,
                Margin = new Padding(0, 7, 7, 0)
            }, "CurveProfile");
            curveProfileCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            curveProfileCombo.Width = 210;
            curveProfileCombo.Margin = new Padding(0, 3, 8, 0);
            curveProfileCombo.SelectedIndexChanged += CurveProfileSelectionChanged;
            LocalizeControl(saveCurveProfileButton, "SaveProfile");
            saveCurveProfileButton.Size = new Size(82, 28);
            saveCurveProfileButton.Margin = new Padding(0, 2, 6, 0);
            saveCurveProfileButton.Click += SaveCurveProfile;
            LocalizeControl(saveCurveProfileAsButton, "SaveProfileAs");
            saveCurveProfileAsButton.Size = new Size(124, 28);
            saveCurveProfileAsButton.Margin = new Padding(0, 2, 6, 0);
            saveCurveProfileAsButton.Click += SaveCurveProfileAs;
            curveProfileActionsButton.Text = "\u2026";
            curveProfileActionsButton.Size = new Size(38, 28);
            curveProfileActionsButton.Margin = new Padding(0, 2, 0, 0);
            curveProfileActionsButton.Click += ShowCurveProfileActions;
            LocalizeItem(renameCurveProfileItem, "RenameProfile");
            LocalizeItem(deleteCurveProfileItem, "DeleteProfile");
            renameCurveProfileItem.Click += RenameCurveProfile;
            deleteCurveProfileItem.Click += DeleteCurveProfile;
            curveProfileActionsMenu.Items.Add(renameCurveProfileItem);
            curveProfileActionsMenu.Items.Add(deleteCurveProfileItem);
            curveProfileBar.Controls.Add(curveProfileLabel);
            curveProfileBar.Controls.Add(curveProfileCombo);
            curveProfileBar.Controls.Add(saveCurveProfileButton);
            curveProfileBar.Controls.Add(saveCurveProfileAsButton);
            curveProfileBar.Controls.Add(curveProfileActionsButton);

            curveEditor.Dock = DockStyle.Fill;
            curveEditor.CurveChanged += CurveEditorChanged;
            curveArea.Controls.Add(curveProfileBar, 0, 0);
            curveArea.Controls.Add(curveEditor, 0, 1);
            curveBox.Controls.Add(curveArea);
            root.Controls.Add(curveBox, 0, 1);

            var curveControls = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 2,
                Padding = new Padding(0, 6, 0, 2)
            };
            curveControls.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            curveControls.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 224));
            curveControls.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            curveControls.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            curveText.Dock = DockStyle.Fill;
            curveText.Font = new Font("Consolas", 9F);
            curveText.TextChanged += CurveTextChanged;
            var applyCurve = LocalizeControl(
                new Button { Dock = DockStyle.Fill }, "Apply");
            var resetCurve = LocalizeControl(
                new Button { Dock = DockStyle.Fill }, "Default");
            var curveButtons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(0, 4, 0, 0)
            };
            applyCurve.Dock = DockStyle.None;
            applyCurve.Size = new Size(84, 34);
            resetCurve.Dock = DockStyle.None;
            resetCurve.Size = new Size(120, 34);
            curveButtons.Controls.Add(applyCurve);
            curveButtons.Controls.Add(resetCurve);
            applyCurve.Click += ApplyCurveText;
            resetCurve.Click += ResetCurve;
            hysteresis.Minimum = 0; hysteresis.Maximum = 15; hysteresis.Dock = DockStyle.Fill;
            interval.Minimum = 500; interval.Maximum = 10000; interval.Increment = 500; interval.Dock = DockStyle.Fill;
            hysteresis.ValueChanged += NumericSettingsChanged;
            interval.ValueChanged += NumericSettingsChanged;

            var hysteresisPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(4, 8, 0, 0)
            };
            var hysteresisLabel = LocalizeControl(new Label
            {
                AutoSize = true,
                Margin = new Padding(0, 5, 8, 0)
            }, "Hysteresis");
            hysteresis.Dock = DockStyle.None;
            hysteresis.Width = 68;
            hysteresisPanel.Controls.Add(hysteresisLabel);
            hysteresisPanel.Controls.Add(hysteresis);

            var intervalPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(4, 8, 0, 0)
            };
            var intervalLabel = LocalizeControl(new Label
            {
                AutoSize = true,
                Margin = new Padding(0, 5, 8, 0)
            }, "Interval");
            interval.Dock = DockStyle.None;
            interval.Width = 76;
            intervalPanel.Controls.Add(intervalLabel);
            intervalPanel.Controls.Add(interval);

            var curveSettingsPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Padding = new Padding(0)
            };
            curveSettingsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            curveSettingsPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            curveSettingsPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            curveSettingsPanel.Controls.Add(intervalPanel, 0, 0);
            curveSettingsPanel.Controls.Add(hysteresisPanel, 0, 1);

            curveControls.Controls.Add(curveText, 0, 0);
            curveControls.Controls.Add(curveButtons, 0, 1);
            curveControls.Controls.Add(curveSettingsPanel, 1, 0);
            curveControls.SetRowSpan(curveSettingsPanel, 2);
            root.Controls.Add(curveControls, 0, 2);

            statusValue.Dock = DockStyle.Fill;
            statusValue.TextAlign = ContentAlignment.MiddleLeft;
            statusValue.ForeColor = Color.DimGray;
            root.Controls.Add(statusValue, 0, 3);

            var trayMenu = new ContextMenuStrip();
            var trayOpen = LocalizeItem(new ToolStripMenuItem(), "TrayOpen");
            trayOpen.Click += delegate { RestoreFromTray(); };
            var traySystem = LocalizeItem(new ToolStripMenuItem(), "TrayAsusSystem");
            traySystem.Click += delegate { systemMode.Checked = true; };
            var trayCurve = LocalizeItem(new ToolStripMenuItem(), "TrayTemperatureCurve");
            trayCurve.Click += delegate { curveMode.Checked = true; };
            trayMenu.Opening += delegate
            {
                traySystem.Image = systemMode.Checked ? trayModeIndicator : null;
                trayCurve.Image = curveMode.Checked ? trayModeIndicator : null;
            };
            trayMenu.Items.Add(trayOpen);
            trayMenu.Items.Add(traySystem);
            trayMenu.Items.Add(trayCurve);
            trayMenu.Items.Add(new ToolStripSeparator());
            var trayExit = LocalizeItem(new ToolStripMenuItem(), "TrayExit");
            trayExit.Click += delegate { exiting = true; Close(); };
            trayMenu.Items.Add(trayExit);
            trayIcon.Text = "Asus Fan Control Kimera";
            Icon applicationIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            AddTrayIconChoice("Black", "TrayIconBlack", applicationIcon ?? SystemIcons.Application);
            AddTrayIconChoice("White", "TrayIconWhite", whiteTrayIcon);
            AddTrayIconChoice("Outlined", "TrayIconOutlined", outlinedTrayIcon);
            trayIcon.ContextMenuStrip = trayMenu;
            trayIcon.MouseDoubleClick += delegate { RestoreFromTray(); };
            Icon = applicationIcon ?? SystemIcons.Application;
        }

        private static Icon LoadTrayIcon(string resourceName)
        {
            using (var stream = typeof(MainForm).Assembly.GetManifestResourceStream(resourceName))
            {
                return new Icon(stream, SystemInformation.SmallIconSize);
            }
        }

        private void AddTrayIconChoice(string style, string textKey, Icon icon)
        {
            var item = LocalizeItem(new ToolStripMenuItem { Name = style, Tag = icon }, textKey);
            item.Click += delegate
            {
                SelectTrayIcon(style);
                Settings.Default.TrayIconStyle = style;
                Settings.Default.Save();
            };
            trayIconStyleMenu.DropDownItems.Add(item);
        }

        private void SelectTrayIcon(string style)
        {
            var items = trayIconStyleMenu.DropDownItems;
            var selected = items[style ?? string.Empty] ?? items["Black"];
            trayIcon.Icon = (Icon)selected.Tag;
            foreach (ToolStripMenuItem item in items)
                item.Checked = item == selected;
        }

        private void LoadSettings()
        {
            bool migrated = Settings.Default.EnsureMigrated();
            SelectTrayIcon(Settings.Default.TrayIconStyle);
            string legacyOwnerSid = Program.NormalizeSid(Settings.Default.InteractiveUserSid);
            string savedLanguage = Strings.NormalizeLanguage(Settings.Default.Language);
            string registryLanguage = Installer.GetPreferredLanguage(Program.InteractiveUserSid);
            if (registryLanguage != null)
            {
                Strings.SetLanguage(registryLanguage);
            }
            else if (savedLanguage != null &&
                Program.CanUseLegacyLanguageForUser(Program.InteractiveUserSid, legacyOwnerSid))
            {
                Strings.SetLanguage(savedLanguage);
                if (migrated)
                    Installer.SavePreferredLanguage(Program.InteractiveUserSid, savedLanguage);
            }
            ApplyLocalizedText();
            if (migrated &&
                !string.IsNullOrEmpty(Program.InteractiveUserSid) &&
                Program.CanUpdateLegacySettingsOwner(Program.InteractiveUserSid, legacyOwnerSid, savedLanguage) &&
                !string.Equals(Settings.Default.InteractiveUserSid, Program.InteractiveUserSid, StringComparison.OrdinalIgnoreCase))
            {
                Settings.Default.InteractiveUserSid = Program.InteractiveUserSid;
                Settings.Default.Save();
            }

            safeLimitsItem.Checked = Settings.Default.SafeLimits;
            releaseOnExitItem.Checked = Settings.Default.ReleaseOnExit;
            minimizeToTrayItem.Checked = Settings.Default.MinimizeToTray;
            startMinimizedItem.Checked = Settings.Default.StartMinimized;
            debugItem.Checked = Settings.Default.DebugEnabled;
            DiagnosticLogger.Configure(Settings.Default.DebugEnabled);
            ConfigureStartupItem();
            manualSpeed.Value = Clamp(Settings.Default.ManualSpeed, 1, 100);
            hysteresis.Value = Clamp(Settings.Default.Hysteresis, 0, 15);
            interval.Value = Clamp(Settings.Default.RefreshInterval, 500, 10000);
            try { curvePoints = FanCurve.Parse(Settings.Default.Curve); }
            catch { curvePoints = FanCurve.Parse(FanCurve.DefaultText); }
            curveEditor.Points = curvePoints;
            curveText.Text = FanCurve.Serialize(curvePoints);
            curveProfiles = CurveProfileStore.Deserialize(Settings.Default.CurveProfiles).ToList();
            CurveProfile activeProfile = FindCurveProfile(Settings.Default.ActiveCurveProfile);
            activeCurveProfileName = activeProfile == null ? null : activeProfile.Name;
            if (migrated &&
                Settings.Default.ActiveCurveProfile != (activeCurveProfileName ?? string.Empty))
            {
                Settings.Default.ActiveCurveProfile = activeCurveProfileName ?? string.Empty;
                Settings.Default.Save();
            }
            RefreshCurveProfileUi();

            if (Settings.Default.Mode == "Curve") curveMode.Checked = true;
            else if (Settings.Default.Mode == "System") systemMode.Checked = true;
            else manualMode.Checked = true;
            loading = false;
        }

        private string InitializeHardware()
        {
            DiagnosticLogger.LogStartup("HARDWARE", "Initializing hardware engine.");
            try
            {
                controller = new AsusFanController();
                DiagnosticLogger.Log("STARTUP", "Motore AsusFanControl inizializzato.");
                DiagnosticLogger.LogStartup("HARDWARE",
                    "Hardware engine initialized; waiting for hardware table.");
                statusValue.Text = Strings.Get("EngineWaiting");
                SetControlsAvailable(false);
                refreshTimer.Interval = (int)interval.Value;
                startupTimer.Start();
                return null;
            }
            catch (Exception ex)
            {
                DiagnosticLogger.Log("ERROR", "Inizializzazione hardware fallita: " + ex);
                DiagnosticLogger.LogStartup("ERROR", "Hardware initialization failed: " + ex);
                statusValue.Text = Strings.Format("HardwareUnavailable", ex.Message);
                statusValue.ForeColor = Color.Firebrick;
                // Mostra Sistema ASUS senza sovrascrivere la modalità salvata:
                // il guasto potrebbe essere temporaneo.
                loading = true;
                systemMode.Checked = true;
                loading = false;
                curveText.Enabled = false;
                SetControlsAvailable(false);
                return ex.Message;
            }
        }

        private async void StartupTimerTick(object sender, EventArgs e)
        {
            startupTimer.Stop();
            try
            {
                int fanCount = await Task.Run(delegate { return controller.FanCount; });
                DiagnosticLogger.Log("STARTUP",
                    string.Format("Hardware pronto; fanCount={0}.", fanCount));
                DiagnosticLogger.LogStartup("HARDWARE",
                    string.Format("Hardware ready; fanCount={0}.", fanCount));
                statusValue.Text = Strings.Format("HardwareReady", fanCount);
                SetControlsAvailable(true);
                DiagnosticLogger.Log("MODE",
                    "Modalità ripristinata all'avvio: " + CurrentModeName());
                ApplySelectedMode(true);
                RefreshHardware(true);
                refreshTimer.Start();
            }
            catch (Exception ex)
            {
                DiagnosticLogger.Log("ERROR", "Tabella hardware non pronta: " + ex);
                DiagnosticLogger.LogStartup("ERROR", "Hardware table not ready: " + ex);
                SetControlsAvailable(false);
                statusValue.ForeColor = Color.Firebrick;
                statusValue.Text = Strings.Format("HardwareNotReady", ex.Message);
                MessageBox.Show(Strings.Format("HardwareNotReadyText", ex.Message),
                    Strings.Get("FansNotDetectedTitle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void SetControlsAvailable(bool enabled)
        {
            manualMode.Enabled = enabled;
            curveMode.Enabled = enabled;
            manualSpeed.Enabled = enabled && manualMode.Checked;
            curveEditor.Enabled = enabled && curveMode.Checked;
        }

        private void ModeChanged(object sender, EventArgs e)
        {
            if (loading || !((RadioButton)sender).Checked)
                return;
            failSafeActive = false;
            ResetSafetyCounters();
            DiagnosticLogger.Log("MODE", "Modalità selezionata: " + CurrentModeName());
            ApplySelectedMode(false);
        }

        private void ApplySelectedMode(bool force)
        {
            manualSpeed.Enabled = manualMode.Checked;
            curveEditor.Enabled = curveMode.Checked;
            curveText.Enabled = curveMode.Checked;
            lastCurveTemperature = int.MinValue;
            lastAppliedSpeed = force ? -1 : lastAppliedSpeed;

            if (systemMode.Checked)
            {
                Settings.Default.Mode = "System";
                ApplySpeed(0, Strings.Get("SystemControlReleased"), true);
            }
            else if (manualMode.Checked)
            {
                Settings.Default.Mode = "Manual";
                ApplyManual(true);
            }
            else if (curveMode.Checked)
            {
                Settings.Default.Mode = "Curve";
                statusValue.Text = Strings.Get("CurveWaiting");
                RefreshHardware(true);
            }
            Settings.Default.Save();
        }

        private void ApplyManual(bool force)
        {
            int speed = SafeSpeed(manualSpeed.Value);
            if (manualSpeed.Value != speed)
                manualSpeed.Value = speed;
            Settings.Default.ManualSpeed = speed;
            Settings.Default.Save();
            ApplySpeed(speed, Strings.Format("ManualStatus", speed), force);
        }

        // I comandi alle ventole vengono eseguiti in background, uno alla volta:
        // una lettura hardware lenta (anche alcuni secondi) non blocca più
        // l'interfaccia. Se arrivano più richieste, conta solo l'ultima.
        private void ApplySpeed(int speed, string status, bool force)
        {
            if (controller == null)
                return;
            if (!force && ExpectedSpeed() == speed)
                return;
            pendingSpeedRequest = new SpeedRequest(speed, status);
            if (!speedWriterActive)
                RunSpeedWriter();
        }

        private int ExpectedSpeed()
        {
            if (pendingSpeedRequest != null)
                return pendingSpeedRequest.Speed;
            return speedWriterActive ? inFlightSpeed : lastAppliedSpeed;
        }

        /// <summary>
        /// Annulla i comandi in attesa o in corso: va chiamato prima di un rilascio
        /// sincrono al firmware (fail-safe, chiusura) perché nessun comando
        /// precedente possa arrivare dopo.
        /// </summary>
        private void CancelPendingSpeedWrites()
        {
            pendingSpeedRequest = null;
            System.Threading.Interlocked.Increment(ref speedWriteGeneration);
        }

        private async void RunSpeedWriter()
        {
            speedWriterActive = true;
            try
            {
                while (pendingSpeedRequest != null && !exiting && !IsDisposed)
                {
                    SpeedRequest request = pendingSpeedRequest;
                    pendingSpeedRequest = null;
                    inFlightSpeed = request.Speed;
                    int generation = speedWriteGeneration;
                    AsusFanController target = controller;
                    bool written;
                    try
                    {
                        written = await Task.Run(delegate
                        {
                            return target.SetAllFans(request.Speed, delegate
                            {
                                return !exiting && System.Threading.Volatile.Read(
                                    ref speedWriteGeneration) == generation;
                            });
                        });
                    }
                    catch (Exception ex)
                    {
                        if (exiting || IsDisposed || generation != speedWriteGeneration)
                            continue;
                        // SetAllFans può aver già restituito le ventole al firmware:
                        // lo stato precedente non è più affidabile, quindi il prossimo
                        // comando deve essere inviato comunque, anche dalla curva.
                        lastAppliedSpeed = -1;
                        lastCurveTemperature = int.MinValue;
                        DiagnosticLogger.Log("ERROR", "Comando ventole fallito: " + ex);
                        statusValue.ForeColor = Color.Firebrick;
                        statusValue.Text = Strings.Format("FanControlError", ex.Message);
                        UpdateTrayText();
                        continue;
                    }

                    // Comando superato da un rilascio al firmware nel frattempo.
                    if (!written || exiting || IsDisposed || generation != speedWriteGeneration)
                        continue;

                    // Solo partendo da ventole forse ferme (firmware, stato ignoto o
                    // velocità sotto il 40%): le piccole variazioni della curva non
                    // devono rimandare continuamente il controllo 0 RPM.
                    if (request.Speed >= 40 && lastAppliedSpeed < 40)
                        zeroRpmCheckNotBefore = DateTime.UtcNow + ZeroRpmGracePeriod;
                    lastAppliedSpeed = request.Speed;
                    DiagnosticLogger.Log("PWM", string.Format(
                        "mode={0}; requested={1}%; duty={2}/255; fans={3}",
                        CurrentModeName(), request.Speed, target.LastDuty, target.LastFanCount));
                    statusValue.ForeColor = Color.DimGray;
                    statusValue.Text = Strings.Format("CommandSent",
                        request.Status, target.LastFanCount, target.LastDuty);
                    UpdateTrayText();
                }
            }
            finally
            {
                speedWriterActive = false;
            }
        }

        private void RefreshTimerTick(object sender, EventArgs e)
        {
            RefreshHardware(false);
        }

        private async void RefreshHardware(bool forceCurve)
        {
            if (controller == null || refreshInProgress || exiting || IsDisposed)
                return;
            refreshInProgress = true;
            try
            {
                HardwareSnapshot snapshot = await Task.Run(delegate
                {
                    ulong measuredTemperature = controller.ReadCpuTemperature();
                    IList<int> fanSpeeds = controller.ReadFanSpeeds();
                    return new HardwareSnapshot(measuredTemperature, fanSpeeds);
                });
                if (exiting || IsDisposed)
                    return;

                ulong rawTemperature = snapshot.Temperature;
                IList<int> speeds = snapshot.FanSpeeds;
                lastObservedTemperature = rawTemperature;
                hasObservedTemperature = true;
                lastObservedFanSpeeds = speeds.ToList();
                consecutiveReadFailures = 0;
                temperatureValue.Text = rawTemperature + " °C";
                rpmValue.Text = string.Join(" / ", speeds.Select((rpm, i) =>
                    string.Format("F{0}: {1}", i + 1, rpm))) + " RPM";
                UpdateTrayText();
                DiagnosticLogger.LogSnapshot(CurrentModeName(), rawTemperature, speeds,
                    lastAppliedSpeed, controller.LastDuty);

                int temperature = rawTemperature > int.MaxValue ? int.MaxValue : (int)rawTemperature;
                bool controllingFans = !systemMode.Checked;
                // Dopo un cambio di velocità le ventole ferme hanno bisogno di
                // qualche secondo per ripartire: niente conteggio 0 RPM in quel periodo.
                if (controllingFans && lastAppliedSpeed >= 40 &&
                    DateTime.UtcNow >= zeroRpmCheckNotBefore &&
                    speeds.Count > 0 && speeds.Any(rpm => rpm <= 0))
                    consecutiveZeroRpmSamples++;
                else
                    consecutiveZeroRpmSamples = 0;

                if (consecutiveZeroRpmSamples >= 3)
                {
                    string affectedFans = string.Join(", ", speeds
                        .Select((rpm, index) => new { rpm, index })
                        .Where(item => item.rpm <= 0)
                        .Select(item => "F" + (item.index + 1)));
                    ActivateFailSafe(Strings.Get("ZeroRpmReason"), affectedFans);
                    return;
                }

                if (temperature < 10 || temperature > 115)
                {
                    consecutiveInvalidTemperatures++;
                    statusValue.ForeColor = Color.Firebrick;
                    statusValue.Text = Strings.Format("InvalidTemperatureStatus",
                        temperature, consecutiveInvalidTemperatures);
                    if (controllingFans && consecutiveInvalidTemperatures >= 2)
                        ActivateFailSafe(Strings.Get("InvalidTemperatureReason"), "-");
                    return;
                }
                consecutiveInvalidTemperatures = 0;

                if (curveMode.Checked &&
                    (forceCurve || lastCurveTemperature == int.MinValue ||
                     Math.Abs(temperature - lastCurveTemperature) >= (int)hysteresis.Value))
                {
                    int speed = SafeSpeed(FanCurve.Evaluate(curvePoints, temperature));
                    // Se il comando fallisce, RunSpeedWriter azzera lastCurveTemperature
                    // e la curva viene riapplicata alla lettura successiva.
                    lastCurveTemperature = temperature;
                    ApplySpeed(speed, Strings.Format("CurveStatus", temperature, speed), false);
                }
            }
            catch (Exception ex)
            {
                consecutiveReadFailures++;
                DiagnosticLogger.Log("ERROR", string.Format(
                    "Lettura hardware fallita ({0}/3): {1}", consecutiveReadFailures, ex));
                statusValue.ForeColor = Color.Firebrick;
                statusValue.Text = Strings.Format("HardwareReadError",
                    consecutiveReadFailures, ex.Message);
                if (consecutiveReadFailures >= 3 && !systemMode.Checked)
                    ActivateFailSafe(Strings.Get("HardwareReadReason"), "-");
            }
            finally
            {
                refreshInProgress = false;
            }
        }

        private int SafeSpeed(int value)
        {
            if (!safeLimitsItem.Checked)
                return Clamp(value, 1, 100);
            return Clamp(value, 40, 99);
        }

        private void CurveEditorChanged(object sender, EventArgs e)
        {
            List<Point> edited;
            try
            {
                // Una curva non valida verrebbe scartata al riavvio insieme
                // all'eventuale profilo che la contiene.
                edited = FanCurve.Parse(FanCurve.Serialize(curveEditor.Points));
            }
            catch (FormatException)
            {
                curveEditor.Points = curvePoints;
                return;
            }
            curvePoints = edited;
            curveText.Text = FanCurve.Serialize(curvePoints);
            SaveCurve();
        }

        private void ApplyCurveText(object sender, EventArgs e)
        {
            CommitCurveText();
        }

        private bool CommitCurveText()
        {
            if (CurveTextMatchesCurrent())
                return true;
            try
            {
                curvePoints = FanCurve.Parse(curveText.Text);
                curveEditor.Points = curvePoints;
                curveText.Text = FanCurve.Serialize(curvePoints);
                SaveCurve();
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, Strings.Get("InvalidCurveTitle"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }

        private void CurveTextChanged(object sender, EventArgs e)
        {
            if (!loading)
                RefreshCurveProfileUi();
        }

        private void ResetCurve(object sender, EventArgs e)
        {
            curvePoints = FanCurve.Parse(FanCurve.DefaultText);
            curveEditor.Points = curvePoints;
            curveText.Text = FanCurve.Serialize(curvePoints);
            SaveCurve();
        }

        private void SaveCurve()
        {
            // Il salvataggio su disco e l'applicazione alle ventole partono 400 ms
            // dopo l'ultima modifica: più punti creati o spostati di seguito
            // producono un solo salvataggio e un solo comando.
            Settings.Default.Curve = FanCurve.Serialize(curvePoints);
            RefreshCurveProfileUi();
            curveCommitTimer.Stop();
            curveCommitTimer.Start();
        }

        private void CurveCommitTimerTick(object sender, EventArgs e)
        {
            curveCommitTimer.Stop();
            Settings.Default.Save();
            lastCurveTemperature = int.MinValue;
            if (curveMode.Checked)
                RefreshHardware(true);
        }

        private void CurveProfileSelectionChanged(object sender, EventArgs e)
        {
            if (updatingCurveProfileUi)
                return;

            var option = curveProfileCombo.SelectedItem as CurveProfileOption;
            if (option == null || string.IsNullOrEmpty(option.ProfileName) ||
                string.Equals(option.ProfileName, activeCurveProfileName,
                    StringComparison.OrdinalIgnoreCase))
                return;

            CurveProfile target = FindCurveProfile(option.ProfileName);
            if (target == null)
            {
                RefreshCurveProfileUi();
                return;
            }

            if (FindCurveProfile(activeCurveProfileName) == null &&
                CurveProfileMatchesCurrent(target))
            {
                activeCurveProfileName = target.Name;
                PersistCurveProfiles();
                RefreshCurveProfileUi();
                return;
            }

            if (!ConfirmLeavingCurrentCurve())
            {
                RefreshCurveProfileUi();
                return;
            }

            ApplyCurveProfile(target);
        }

        private void SaveCurveProfile(object sender, EventArgs e)
        {
            SaveActiveCurveProfile(true);
        }

        private void SaveCurveProfileAs(object sender, EventArgs e)
        {
            SaveCurrentCurveAsProfile();
        }

        private bool SaveActiveCurveProfile(bool reportStatus)
        {
            CurveProfile profile = FindCurveProfile(activeCurveProfileName);
            if (profile == null || curvePoints == null || !CommitCurveText())
                return false;

            CurveProfile current = CaptureCurrentCurveProfile(profile.Name);
            profile.Curve = current.Curve;
            profile.Hysteresis = current.Hysteresis;
            profile.RefreshInterval = current.RefreshInterval;
            PersistCurveProfiles();
            RefreshCurveProfileUi();
            DiagnosticLogger.Log("PROFILE", "Profilo curva aggiornato: " + profile.Name);
            if (reportStatus)
            {
                statusValue.ForeColor = Color.DimGray;
                statusValue.Text = Strings.Format("ProfileSavedStatus", profile.Name);
            }
            return true;
        }

        private bool SaveCurrentCurveAsProfile()
        {
            if (curvePoints == null || !CommitCurveText())
                return false;

            string name;
            if (!TryGetCurveProfileName("SaveProfileAsTitle", "ProfileNamePrompt",
                string.Empty, null, out name))
                return false;

            curveProfiles.Add(CaptureCurrentCurveProfile(name));
            activeCurveProfileName = name;
            PersistCurveProfiles();
            RefreshCurveProfileUi();
            DiagnosticLogger.Log("PROFILE", "Profilo curva creato: " + name);
            statusValue.ForeColor = Color.DimGray;
            statusValue.Text = Strings.Format("ProfileSavedStatus", name);
            return true;
        }

        private void ShowCurveProfileActions(object sender, EventArgs e)
        {
            bool hasProfile = FindCurveProfile(activeCurveProfileName) != null;
            renameCurveProfileItem.Enabled = hasProfile;
            deleteCurveProfileItem.Enabled = hasProfile;
            if (hasProfile)
                curveProfileActionsMenu.Show(curveProfileActionsButton,
                    new Point(0, curveProfileActionsButton.Height));
        }

        private void RenameCurveProfile(object sender, EventArgs e)
        {
            CurveProfile profile = FindCurveProfile(activeCurveProfileName);
            if (profile == null)
                return;

            string name;
            if (!TryGetCurveProfileName("RenameProfileTitle", "ProfileNamePrompt",
                profile.Name, profile.Name, out name) ||
                string.Equals(name, profile.Name, StringComparison.Ordinal))
                return;

            string oldName = profile.Name;
            profile.Name = name;
            activeCurveProfileName = name;
            PersistCurveProfiles();
            RefreshCurveProfileUi();
            DiagnosticLogger.Log("PROFILE", string.Format(
                "Profilo curva rinominato: {0} -> {1}", oldName, name));
        }

        private void DeleteCurveProfile(object sender, EventArgs e)
        {
            CurveProfile profile = FindCurveProfile(activeCurveProfileName);
            if (profile == null || MessageBox.Show(
                Strings.Format("DeleteProfilePrompt", profile.Name),
                Strings.Get("DeleteProfileTitle"), MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            curveProfiles.Remove(profile);
            activeCurveProfileName = null;
            PersistCurveProfiles();
            RefreshCurveProfileUi();
            DiagnosticLogger.Log("PROFILE", "Profilo curva eliminato: " + profile.Name);
            statusValue.ForeColor = Color.DimGray;
            statusValue.Text = Strings.Format("ProfileDeletedStatus", profile.Name);
        }

        private bool ConfirmLeavingCurrentCurve()
        {
            CurveProfile activeProfile = FindCurveProfile(activeCurveProfileName);
            if (activeProfile != null && CurveProfileMatchesCurrent(activeProfile))
                return true;

            string message = activeProfile == null
                ? Strings.Get("UnsavedCurrentCurvePrompt")
                : Strings.Format("UnsavedProfilePrompt", activeProfile.Name);
            DialogResult answer = MessageBox.Show(message,
                Strings.Get("UnsavedProfileTitle"), MessageBoxButtons.YesNoCancel,
                MessageBoxIcon.Question);
            if (answer == DialogResult.Cancel)
                return false;
            if (answer == DialogResult.No)
                return true;
            return activeProfile == null
                ? SaveCurrentCurveAsProfile()
                : SaveActiveCurveProfile(false);
        }

        private void ApplyCurveProfile(CurveProfile profile)
        {
            bool previousLoading = loading;
            loading = true;
            try
            {
                curvePoints = FanCurve.Parse(profile.Curve);
                curveEditor.Points = curvePoints;
                curveText.Text = FanCurve.Serialize(curvePoints);
                hysteresis.Value = Clamp(profile.Hysteresis, 0, 15);
                interval.Value = Clamp(profile.RefreshInterval, 500, 10000);
                activeCurveProfileName = profile.Name;
                Settings.Default.Curve = curveText.Text;
                Settings.Default.Hysteresis = (int)hysteresis.Value;
                Settings.Default.RefreshInterval = (int)interval.Value;
                Settings.Default.ActiveCurveProfile = activeCurveProfileName;
                Settings.Default.Save();
                refreshTimer.Interval = (int)interval.Value;
            }
            finally
            {
                loading = previousLoading;
            }

            lastCurveTemperature = int.MinValue;
            RefreshCurveProfileUi();
            DiagnosticLogger.Log("PROFILE", "Profilo curva caricato: " + profile.Name);
            if (curveMode.Checked)
                RefreshHardware(true);
        }

        private CurveProfile CaptureCurrentCurveProfile(string name)
        {
            return new CurveProfile
            {
                Name = name,
                Curve = FanCurve.Serialize(curvePoints),
                Hysteresis = (int)hysteresis.Value,
                RefreshInterval = (int)interval.Value
            };
        }

        private CurveProfile FindCurveProfile(string name)
        {
            if (string.IsNullOrEmpty(name))
                return null;
            return curveProfiles.FirstOrDefault(profile => string.Equals(
                profile.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        private bool CurveProfileMatchesCurrent(CurveProfile profile)
        {
            return profile != null && curvePoints != null &&
                CurveTextMatchesCurrent() &&
                string.Equals(profile.Curve, FanCurve.Serialize(curvePoints),
                    StringComparison.Ordinal) &&
                profile.Hysteresis == (int)hysteresis.Value &&
                profile.RefreshInterval == (int)interval.Value;
        }

        private bool CurveTextMatchesCurrent()
        {
            return curvePoints != null && string.Equals(curveText.Text,
                FanCurve.Serialize(curvePoints), StringComparison.Ordinal);
        }

        private void PersistCurveProfiles()
        {
            Settings.Default.CurveProfiles = CurveProfileStore.Serialize(curveProfiles);
            Settings.Default.ActiveCurveProfile = activeCurveProfileName ?? string.Empty;
            Settings.Default.Save();
        }

        private void RefreshCurveProfileUi()
        {
            if (curveProfileCombo.IsDisposed)
                return;

            bool previousUpdating = updatingCurveProfileUi;
            updatingCurveProfileUi = true;
            curveProfileCombo.BeginUpdate();
            try
            {
                curveProfileCombo.Items.Clear();
                CurveProfile activeProfile = FindCurveProfile(activeCurveProfileName);
                int selectedIndex = -1;
                if (activeProfile == null)
                {
                    curveProfileCombo.Items.Add(new CurveProfileOption(
                        null, Strings.Get("CurrentCurve")));
                    selectedIndex = 0;
                }

                foreach (CurveProfile profile in curveProfiles)
                {
                    bool active = activeProfile != null && string.Equals(
                        activeProfile.Name, profile.Name, StringComparison.OrdinalIgnoreCase);
                    string label = profile.Name +
                        (active && !CurveProfileMatchesCurrent(profile) ? " *" : string.Empty);
                    int index = curveProfileCombo.Items.Add(
                        new CurveProfileOption(profile.Name, label));
                    if (active)
                        selectedIndex = index;
                }
                curveProfileCombo.SelectedIndex = selectedIndex;
                bool hasActiveProfile = activeProfile != null;
                saveCurveProfileButton.Enabled = hasActiveProfile;
                curveProfileActionsButton.Enabled = hasActiveProfile;
            }
            finally
            {
                curveProfileCombo.EndUpdate();
                updatingCurveProfileUi = previousUpdating;
            }
        }

        private bool TryGetCurveProfileName(string titleKey, string promptKey,
            string initialName, string ignoredExistingName, out string name)
        {
            name = null;
            while (true)
            {
                string candidate;
                if (!ShowCurveProfileNameDialog(Strings.Get(titleKey),
                    Strings.Get(promptKey), initialName, out candidate))
                    return false;

                candidate = candidate.Trim();
                if (!CurveProfileStore.IsValidName(candidate))
                {
                    MessageBox.Show(Strings.Format("InvalidProfileName",
                        CurveProfileStore.MaximumNameLength), Strings.Get("InvalidProfileTitle"),
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    initialName = candidate;
                    continue;
                }

                CurveProfile existing = FindCurveProfile(candidate);
                if (existing != null && !string.Equals(existing.Name,
                    ignoredExistingName, StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show(Strings.Format("DuplicateProfileName", candidate),
                        Strings.Get("InvalidProfileTitle"), MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    initialName = candidate;
                    continue;
                }

                name = candidate;
                return true;
            }
        }

        private bool ShowCurveProfileNameDialog(string title, string prompt,
            string initialName, out string name)
        {
            using (var dialog = new Form())
            using (var label = new Label())
            using (var textBox = new TextBox())
            using (var okButton = new Button())
            using (var cancelButton = new Button())
            {
                dialog.Text = title;
                dialog.Font = Font;
                dialog.FormBorderStyle = FormBorderStyle.FixedDialog;
                dialog.StartPosition = FormStartPosition.CenterParent;
                dialog.ClientSize = new Size(430, 130);
                dialog.MaximizeBox = false;
                dialog.MinimizeBox = false;
                dialog.ShowInTaskbar = false;
                label.Text = prompt;
                label.SetBounds(12, 12, 406, 24);
                textBox.Text = initialName ?? string.Empty;
                textBox.MaxLength = CurveProfileStore.MaximumNameLength;
                textBox.SetBounds(12, 40, 406, 24);
                okButton.Text = Strings.Get("OK");
                okButton.DialogResult = DialogResult.OK;
                okButton.SetBounds(246, 88, 80, 28);
                cancelButton.Text = Strings.Get("Cancel");
                cancelButton.DialogResult = DialogResult.Cancel;
                cancelButton.SetBounds(338, 88, 80, 28);
                dialog.Controls.AddRange(new Control[]
                {
                    label, textBox, okButton, cancelButton
                });
                dialog.AcceptButton = okButton;
                dialog.CancelButton = cancelButton;
                dialog.Shown += delegate
                {
                    textBox.Focus();
                    textBox.SelectAll();
                };
                bool accepted = dialog.ShowDialog(this) == DialogResult.OK;
                name = accepted ? textBox.Text : null;
                return accepted;
            }
        }

        private void SettingsMenuChanged(object sender, EventArgs e)
        {
            if (loading)
                return;

            if (ReferenceEquals(sender, safeLimitsItem) && !safeLimitsItem.Checked)
            {
                DialogResult answer = MessageBox.Show(
                    Strings.Get("UnsafeLimitsText"), Strings.Get("UnsafeLimitsTitle"),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (answer != DialogResult.Yes)
                {
                    loading = true;
                    safeLimitsItem.Checked = true;
                    loading = false;
                }
            }

            if (ReferenceEquals(sender, releaseOnExitItem) && !releaseOnExitItem.Checked)
            {
                DialogResult answer = MessageBox.Show(
                    Strings.Get("ReleaseDisabledText"), Strings.Get("ReleaseDisabledTitle"),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (answer != DialogResult.Yes)
                {
                    loading = true;
                    releaseOnExitItem.Checked = true;
                    loading = false;
                }
            }

            Settings.Default.SafeLimits = safeLimitsItem.Checked;
            Settings.Default.ReleaseOnExit = releaseOnExitItem.Checked;
            Settings.Default.MinimizeToTray = minimizeToTrayItem.Checked;
            Settings.Default.StartMinimized = startMinimizedItem.Checked;
            Settings.Default.Save();
            if (manualMode.Checked) ApplyManual(true);
            if (curveMode.Checked) RefreshHardware(true);
        }

        private void NumericSettingsChanged(object sender, EventArgs e)
        {
            if (loading)
                return;
            Settings.Default.Hysteresis = (int)hysteresis.Value;
            Settings.Default.RefreshInterval = (int)interval.Value;
            Settings.Default.Save();
            refreshTimer.Interval = (int)interval.Value;
            RefreshCurveProfileUi();
            lastCurveTemperature = int.MinValue;
        }

        private void StartWithWindowsChanged(object sender, EventArgs e)
        {
            if (loading)
                return;
            try
            {
                string sid = Program.InteractiveUserSid;
                if (string.IsNullOrEmpty(sid))
                    throw new InvalidOperationException(
                        Strings.Get("InteractiveProfileUnavailable"));
                if (startWithWindowsItem.Checked)
                {
                    // L'attività avvia Kimera con privilegi elevati senza conferma:
                    // è consentita solo verso la copia protetta in Program Files.
                    if (!Installer.IsRunningFromInstallDirectory)
                        throw new InvalidOperationException(Strings.Get("StartupRequiresInstall"));
                    StartupTask.Create(Application.ExecutablePath, sid);
                    DiagnosticLogger.Log("STARTUP", "Attività pianificata di avvio creata.");
                }
                else
                {
                    StartupTask.Delete();
                    DiagnosticLogger.Log("STARTUP", "Attività pianificata di avvio rimossa.");
                }
                StartupTask.DeleteLegacyRun(sid);
            }
            catch (Exception ex)
            {
                DiagnosticLogger.Log("ERROR", "Avvio automatico non modificato: " + ex);
                MessageBox.Show(Strings.Format("StartupChangeFailed", ex.Message),
                    "Kimera", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                loading = true;
                startWithWindowsItem.Checked = IsStartupEnabled();
                loading = false;
            }
        }

        private void DebugChanged(object sender, EventArgs e)
        {
            if (loading)
                return;
            if (!debugItem.Checked)
                DiagnosticLogger.Log("DEBUG", "Registro diagnostico disabilitato.");
            Settings.Default.DebugEnabled = debugItem.Checked;
            Settings.Default.Save();
            DiagnosticLogger.Configure(debugItem.Checked);
            statusValue.ForeColor = Color.DimGray;
            statusValue.Text = debugItem.Checked
                ? Strings.Format("DebugEnabled", DiagnosticLogger.LogPath)
                : Strings.Get("DebugDisabled");
        }

        private bool IsStartupEnabled()
        {
            try
            {
                return StartupTask.GetCommand() != null ||
                    StartupTask.LegacyRunExists(Program.InteractiveUserSid);
            }
            catch { return false; }
        }

        private void ConfigureStartupItem()
        {
            string sid = Program.InteractiveUserSid;
            bool installed = Installer.IsRunningFromInstallDirectory;
            bool enabled = IsStartupEnabled();
            // Fuori da Program Files resta disponibile solo per disattivarlo.
            startWithWindowsItem.Enabled = !string.IsNullOrEmpty(sid) && (installed || enabled);
            startWithWindowsItem.ToolTipText = installed ? null : Strings.Get("StartupRequiresInstall");
            startWithWindowsItem.Checked = enabled;
            if (!installed || string.IsNullOrEmpty(sid) || !enabled)
                return;

            // Ripara l'avvio automatico: migra la vecchia chiave Run e riallinea
            // l'attività se punta a un altro eseguibile.
            try
            {
                string command = StartupTask.GetCommand();
                bool legacy = StartupTask.LegacyRunExists(sid);
                if (legacy || command == null ||
                    !Installer.PathsEqual(command, Application.ExecutablePath))
                {
                    StartupTask.Create(Application.ExecutablePath, sid);
                    StartupTask.DeleteLegacyRun(sid);
                    DiagnosticLogger.Log("STARTUP", "Avvio automatico riallineato all'attività pianificata.");
                }
            }
            catch (Exception ex)
            {
                DiagnosticLogger.Log("ERROR", "Riallineamento avvio automatico fallito: " + ex);
            }
        }

        private void InstallKimera(object sender, EventArgs e)
        {
            if (Installer.IsRunningFromInstallDirectory)
                return;
            if (MessageBox.Show(Strings.Format("InstallFromMenuPrompt", Installer.InstallDirectory),
                Strings.Get("InstallTitle"), MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            if (!Installer.Install(Program.InteractiveUserSid))
                return;
            // PsExec servirà dal prossimo avvio (attività pianificata o menu Start).
            Installer.EnsureInstalledPsExec();

            DiagnosticLogger.Log("SETUP", "Kimera installato in " + Installer.InstallDirectory);
            exiting = true;
            Close();
            try
            {
                Program.StartReplacementInstance(Installer.InstalledExecutable);
            }
            catch (Exception ex)
            {
                DiagnosticLogger.Log("ERROR", "Avvio della copia installata fallito: " + ex);
                MessageBox.Show(Strings.Format("RestartFailed", ex.Message), "Kimera",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void UninstallKimera(object sender, EventArgs e)
        {
            if (!Installer.IsRunningFromInstallDirectory ||
                MessageBox.Show(Strings.Format("UninstallPrompt", Installer.InstallDirectory),
                    Strings.Get("UninstallTitle"), MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;
            try
            {
                StartupTask.Delete();
                if (!string.IsNullOrEmpty(Program.InteractiveUserSid))
                    StartupTask.DeleteLegacyRun(Program.InteractiveUserSid);
                Installer.ScheduleUninstall();
            }
            catch (Exception ex)
            {
                DiagnosticLogger.Log("ERROR", "Disinstallazione fallita: " + ex);
                MessageBox.Show(Strings.Format("UninstallFailed", ex.Message),
                    Strings.Get("UninstallTitle"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            DiagnosticLogger.Log("SETUP", "Disinstallazione avviata.");
            uninstalling = true;
            exiting = true;
            Close();
        }

        /// <summary>Chiusura ordinata richiesta da un'installazione (thread qualsiasi).</summary>
        internal void RequestShutdown()
        {
            try
            {
                BeginInvoke((MethodInvoker)delegate
                {
                    DiagnosticLogger.Log("SHUTDOWN", "Chiusura richiesta dall'installazione di un aggiornamento.");
                    exiting = true;
                    Close();
                });
            }
            catch (InvalidOperationException)
            {
                // Finestra non ancora creata o già chiusa.
            }
        }

        private void MainFormShown(object sender, EventArgs e)
        {
            if (Settings.Default.StartMinimized)
                MinimizeToTray();
        }

        private void MainFormResize(object sender, EventArgs e)
        {
            if (WindowState == FormWindowState.Minimized && minimizeToTrayItem.Checked)
                MinimizeToTray();
        }

        private void MinimizeToTray()
        {
            Hide();
            trayIcon.Visible = true;
        }

        private void RestoreFromTray()
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
            trayIcon.Visible = false;
        }

        private void MainFormClosing(object sender, FormClosingEventArgs e)
        {
            if (!exiting && minimizeToTrayItem.Checked && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                MinimizeToTray();
                return;
            }

            // Blocca anche le letture hardware ancora in corso in background.
            exiting = true;
            CancelPendingSpeedWrites();
            refreshTimer.Stop();
            startupTimer.Stop();
            if (curveCommitTimer.Enabled)
            {
                curveCommitTimer.Stop();
                Settings.Default.Save();
            }
            curveCommitTimer.Dispose();
            DiagnosticLogger.Log("SHUTDOWN", "Chiusura applicazione richiesta.");
            try
            {
                // Dopo la disinstallazione nessuno potrebbe più restituire il controllo.
                if (controller != null && (releaseOnExitItem.Checked || uninstalling))
                {
                    controller.ReleaseControl();
                    DiagnosticLogger.Log("PWM",
                        "Controllo ventole restituito al firmware durante la chiusura.");
                }
            }
            catch (Exception ex)
            {
                DiagnosticLogger.Log("ERROR",
                    "Rilascio normale durante la chiusura fallito: " + ex);
                if (controller != null)
                    controller.TryEmergencyRelease();
            }
            if (controller != null)
                controller.Dispose();
            trayIcon.Visible = false;
            trayIcon.Dispose();
            whiteTrayIcon.Dispose();
            outlinedTrayIcon.Dispose();
            trayModeIndicator.Dispose();
            curveProfileActionsMenu.Dispose();
        }

        private void ResetSettings(object sender, EventArgs e)
        {
            if (Settings.Default.MigrationFailed)
            {
                DiagnosticLogger.LogStartup("WARNING",
                    "ResetSettings blocked because settings migration failed during this startup.");
                MessageBox.Show(
                    Strings.Format("SettingsMigrationFailed",
                        Settings.Default.MigrationErrorMessage ?? string.Empty,
                        Program.FormatStartupLogHint()),
                    Strings.Get("ErrorTitle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (MessageBox.Show(Strings.Get("ResetPrompt"), "Kimera",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            Settings.Default.Reset();
            // Evita che Upgrade() reimporti le impostazioni di una versione precedente.
            Settings.Default.UpgradeRequired = false;
            Settings.Default.InteractiveUserSid = Program.InteractiveUserSid ?? string.Empty;
            Settings.Default.Save();
            Installer.ClearPreferredLanguage(Program.InteractiveUserSid);
            exiting = true;
            Close();
            try
            {
                Program.StartReplacementInstance();
            }
            catch (Exception ex)
            {
                DiagnosticLogger.Log("ERROR", "Riavvio dopo il ripristino fallito: " + ex);
                MessageBox.Show(Strings.Format("RestartFailed", ex.Message), "Kimera",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ShowAbout(object sender, EventArgs e)
        {
            string version = Assembly.GetExecutingAssembly().GetName().Version.ToString();
            MessageBox.Show(Strings.Format("AboutText", version), Strings.Get("About"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private T LocalizeControl<T>(T control, string key) where T : Control
        {
            localizedControls[control] = key;
            control.Text = Strings.Get(key);
            return control;
        }

        private T LocalizeItem<T>(T item, string key) where T : ToolStripItem
        {
            localizedItems[item] = key;
            item.Text = Strings.Get(key);
            return item;
        }

        private void ApplyLocalizedText()
        {
            foreach (KeyValuePair<Control, string> entry in localizedControls)
                entry.Key.Text = Strings.Get(entry.Value);
            foreach (KeyValuePair<ToolStripItem, string> entry in localizedItems)
                entry.Key.Text = Strings.Get(entry.Value);

            italianLanguageItem.Checked = Strings.CurrentLanguage == Strings.Italian;
            englishLanguageItem.Checked = Strings.CurrentLanguage == Strings.English;
            russianLanguageItem.Checked = Strings.CurrentLanguage == Strings.Russian;
            curveEditor.RefreshText();
            if (curvePoints != null)
                RefreshCurveProfileUi();
            PerformLayout();
        }

        private void ChangeLanguage(string language)
        {
            string normalized = Strings.NormalizeLanguage(language);
            if (normalized == null || Strings.CurrentLanguage == normalized)
                return;

            Strings.SetLanguage(normalized);
            if (!Settings.Default.MigrationFailed)
            {
                Installer.SavePreferredLanguage(Program.InteractiveUserSid, Strings.CurrentLanguage);
                string legacyOwnerSid = Program.NormalizeSid(Settings.Default.InteractiveUserSid);
                string legacyLanguage = Strings.NormalizeLanguage(Settings.Default.Language);
                if (Program.CanUpdateLegacySettingsOwner(
                    Program.InteractiveUserSid, legacyOwnerSid, legacyLanguage))
                {
                    Settings.Default.Language = Strings.CurrentLanguage;
                    Settings.Default.Save();
                }
            }
            ApplyLocalizedText();
            statusValue.ForeColor = Color.DimGray;
            statusValue.Text = Strings.Get("LanguageChanged");
            if (!failSafeActive)
                UpdateTrayText();
        }

        private static int Clamp(int value, int minimum, int maximum)
        {
            return Math.Max(minimum, Math.Min(maximum, value));
        }

        private static Bitmap CreateTrayModeIndicator()
        {
            var indicator = new Bitmap(16, 16);
            using (Graphics graphics = Graphics.FromImage(indicator))
            {
                graphics.Clear(Color.Transparent);
                graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                graphics.FillEllipse(Brushes.Black, 4, 4, 8, 8);
            }
            return indicator;
        }

        private void UpdateTrayText()
        {
            if (failSafeActive)
                return;

            string text = lastAppliedSpeed == 0
                ? Strings.Get("TraySystem")
                : lastAppliedSpeed > 0
                    ? string.Format("Kimera - {0}% PWM", lastAppliedSpeed)
                    : "Asus Fan Control Kimera";
            if (hasObservedTemperature)
                text += string.Format(" - {0} °C", lastObservedTemperature);

            trayIcon.Text = TruncateTrayText(text);
        }

        private static string TruncateTrayText(string text)
        {
            return text.Length <= 63 ? text : text.Substring(0, 63);
        }

        private void ResetSafetyCounters()
        {
            consecutiveReadFailures = 0;
            consecutiveInvalidTemperatures = 0;
            consecutiveZeroRpmSamples = 0;
        }

        private void ActivateFailSafe(string reason, string affectedFans)
        {
            if (failSafeActive || exiting || IsDisposed)
                return;

            failSafeActive = true;
            int pwmBeforeFailSafe = lastAppliedSpeed;
            int dutyBeforeFailSafe = controller == null ? -1 : controller.LastDuty;
            // Nessun comando in attesa o in corso può arrivare dopo il rilascio.
            CancelPendingSpeedWrites();
            bool released = false;
            try
            {
                if (controller != null)
                {
                    controller.ReleaseControl();
                    released = true;
                }
            }
            catch
            {
                if (controller != null)
                    released = controller.TryEmergencyRelease();
            }

            lastAppliedSpeed = released ? 0 : lastAppliedSpeed;
            bool previousLoading = loading;
            loading = true;
            systemMode.Checked = true;
            loading = previousLoading;
            manualSpeed.Enabled = false;
            curveEditor.Enabled = false;
            curveText.Enabled = false;
            Settings.Default.Mode = "System";
            Settings.Default.Save();

            statusValue.ForeColor = Color.Firebrick;
            statusValue.Text = released
                ? Strings.Format("FailSafeReleasedStatus", reason)
                : Strings.Format("FailSafeUnconfirmedStatus", reason);
            string rpmSnapshot = lastObservedFanSpeeds == null ||
                lastObservedFanSpeeds.Count == 0
                ? "-"
                : string.Join(", ", lastObservedFanSpeeds.Select((rpm, index) =>
                    string.Format("F{0}:{1} RPM", index + 1, rpm)));
            string snapshot = Strings.Format("Snapshot",
                lastObservedTemperature, rpmSnapshot, pwmBeforeFailSafe,
                dutyBeforeFailSafe);
            DiagnosticLogger.Log("FAILSAFE", string.Format(
                "cause={0}; affectedFans={1}; released={2}; {3}",
                reason, affectedFans, released, snapshot));
            trayIcon.Text = TruncateTrayText("Kimera - FAIL-SAFE");
            trayIcon.BalloonTipTitle = "Asus Fan Control Kimera - FAIL-SAFE";
            trayIcon.BalloonTipText = statusValue.Text;
            trayIcon.BalloonTipIcon = ToolTipIcon.Error;
            if (trayIcon.Visible)
                trayIcon.ShowBalloonTip(10000);

            if (failSafeDialog == null || failSafeDialog.IsDisposed)
            {
                failSafeDialog = new FailSafeDialog(
                    DateTime.Now, reason, affectedFans, snapshot, released);
                failSafeDialog.FormClosed += delegate
                {
                    failSafeDialog = null;
                    // Avviso confermato: Kimera è in Sistema ASUS e il testo
                    // dell'icona può tornare a mostrare lo stato reale.
                    failSafeActive = false;
                    if (!exiting && !IsDisposed)
                        UpdateTrayText();
                };
                failSafeDialog.Show();
                failSafeDialog.Activate();
            }
        }

        internal void HandleUnhandledException(Exception exception)
        {
            DiagnosticLogger.Log("ERROR", "Eccezione UI non gestita: " + exception);
            ActivateFailSafe(Strings.Format("UnexpectedError", exception.Message), "-");
        }

        private string CurrentModeName()
        {
            if (curveMode.Checked)
                return "Curve";
            if (manualMode.Checked)
                return "Manual";
            return "System";
        }

        internal void TryEmergencyReleaseHardware()
        {
            try
            {
                if (controller != null)
                    controller.TryEmergencyRelease();
            }
            catch { }
        }

        private sealed class CurveProfileOption
        {
            internal readonly string ProfileName;
            private readonly string displayText;

            internal CurveProfileOption(string profileName, string displayText)
            {
                ProfileName = profileName;
                this.displayText = displayText;
            }

            public override string ToString()
            {
                return displayText;
            }
        }

        private sealed class SpeedRequest
        {
            internal readonly int Speed;
            internal readonly string Status;

            internal SpeedRequest(int speed, string status)
            {
                Speed = speed;
                Status = status;
            }
        }

        private sealed class HardwareSnapshot
        {
            internal readonly ulong Temperature;
            internal readonly IList<int> FanSpeeds;

            internal HardwareSnapshot(ulong temperature, IList<int> fanSpeeds)
            {
                Temperature = temperature;
                FanSpeeds = fanSpeeds;
            }
        }
    }
}
