using System;
using System.Drawing;
using System.Windows.Forms;

namespace FormNewUI.Demo
{
    internal static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
#if NET8_0_OR_GREATER
            ApplicationConfiguration.Initialize();
#else
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
#endif
            // 可选：--shot <png> 离屏渲染一张演示窗体截图后退出（方便生成文档截图）
            if (args != null && args.Length >= 2 && args[0] == "--shot")
            {
                using (DemoForm f = new DemoForm())
                {
                    f.StartPosition = FormStartPosition.Manual;
                    f.Location = new Point(0, 0);
                    f.Show();
                    Application.DoEvents();
                    System.Threading.Thread.Sleep(900);
                    Application.DoEvents();
                    using (Bitmap bmp = new Bitmap(f.Width, f.Height))
                    {
                        f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                        bmp.Save(args[1], System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
                return;
            }
            Application.Run(new DemoForm());
        }
    }
}
