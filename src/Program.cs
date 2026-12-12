using System;
using System.Reflection;
using System.Windows.Forms;

namespace SoundPadLite
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            AppDomain.CurrentDomain.AssemblyResolve += ResolveEmbedded;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += (s, e) => Log.Write(e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Log.Write(e.ExceptionObject as Exception);

            // Второй экземпляр играл бы те же звуки одновременно с первым:
            // получалась бы каша/треск и двойная громкость. Поэтому — один exe.
            bool created;
            using (var mutex = new System.Threading.Mutex(true, "SoundPro_SingleInstance_9F31", out created))
            {
                if (!created)
                {
                    MessageBox.Show("SoundPro уже запущен.", "SoundPro",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                try
                {
                    Application.Run(new MainForm());
                }
                catch (Exception ex)
                {
                    Log.Write(ex);
                    MessageBox.Show(ex.Message, "SoundPro — ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        // NAudio.dll встроена в exe — приложение можно носить одним файлом.
        private static Assembly ResolveEmbedded(object sender, ResolveEventArgs args)
        {
            if (!args.Name.StartsWith("NAudio", StringComparison.OrdinalIgnoreCase)) return null;
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("NAudio.dll"))
            {
                if (stream == null) return null;
                var data = new byte[stream.Length];
                stream.Read(data, 0, data.Length);
                return Assembly.Load(data);
            }
        }
    }
}
