using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using System.Drawing;
using System.Configuration;
using System.IO;

namespace WhereAreWe
{
    static class Program
    {
        /// <summary>
        /// The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main()
        {
            try
            {
                if (Properties.Settings.Default.MaxUndoActions == -1)
                {
                    File.WriteAllText(AppDomain.CurrentDomain.SetupInformation.ConfigurationFile, Properties.Resources.app);
                }
            }
            catch(Exception)
            {
                if (MessageBox.Show("Could not locate the application's .config file.  Create a new file?", "Create new app.config file?", MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation) != System.Windows.Forms.DialogResult.Yes)
                    return;
                File.WriteAllText(AppDomain.CurrentDomain.SetupInformation.ConfigurationFile, Properties.Resources.app);
                Application.Restart();
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string language = Properties.Settings.Default.InterfaceLanguage;
            if (language == "de" || language == "en")
                System.Threading.Thread.CurrentThread.CurrentUICulture = System.Globalization.CultureInfo.GetCultureInfo(language);
            using (var main = new MainForm())
            {
                Application.Run(main);
                if (main.LanguageAfterRestart != null)
                    Application.Restart();
            }
        }
    }
}

namespace WhereAreWe.Properties
{
    internal sealed partial class Settings
    {
        internal bool TrySaveInterfaceLanguage(string language)
        {
            string previousLanguage = InterfaceLanguage;
            InterfaceLanguage = language;
            try
            {
                Save();
                return true;
            }
            catch (ConfigurationErrorsException)
            {
                InterfaceLanguage = previousLanguage;
                return false;
            }
        }

        [UserScopedSetting]
        [DefaultSettingValue("")]
        public string XeenDataDirectory
        {
            get { return (string)this[nameof(XeenDataDirectory)]; }
            set { this[nameof(XeenDataDirectory)] = value; }
        }

        [UserScopedSetting]
        [DefaultSettingValue("")]
        public string XeenEnglishDataDirectory
        {
            get { return (string)this[nameof(XeenEnglishDataDirectory)]; }
            set { this[nameof(XeenEnglishDataDirectory)] = value; }
        }

        [UserScopedSetting]
        [DefaultSettingValue("ScummVM")]
        public string EobEmulator
        {
            get { return (string)this[nameof(EobEmulator)]; }
            set { this[nameof(EobEmulator)] = value; }
        }

        [UserScopedSetting]
        [DefaultSettingValue("ScummVM")]
        public string Eob2Emulator
        {
            get { return (string)this[nameof(Eob2Emulator)]; }
            set { this[nameof(Eob2Emulator)] = value; }
        }

        internal bool UsesScummVm
        {
            get { return Environment.Is64BitProcess && Game == GameNames.MightAndMagic45 && XeenEmulator == "ScummVM"; }
        }

        [UserScopedSetting]
        [DefaultSettingValue("DOSBox")]
        public string XeenEmulator
        {
            get { return (string)this[nameof(XeenEmulator)]; }
            set { this[nameof(XeenEmulator)] = value; }
        }

        [UserScopedSetting]
        [DefaultSettingValue("True")]
        public bool ScummVmAutoFitMap
        {
            get { return (bool)this[nameof(ScummVmAutoFitMap)]; }
            set { this[nameof(ScummVmAutoFitMap)] = value; }
        }

        [UserScopedSetting]
        [DefaultSettingValue("")]
        public string InterfaceLanguage
        {
            get { return (string)this[nameof(InterfaceLanguage)]; }
            set { this[nameof(InterfaceLanguage)] = value; }
        }
    }
}
