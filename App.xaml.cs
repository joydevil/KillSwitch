using System;
using System.Windows;

namespace KillSwitch
{
    public partial class App : System.Windows.Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            DispatcherUnhandledException += (_, args) =>
            {
                System.Windows.MessageBox.Show(args.Exception.ToString(), "Ошибка запуска");
                args.Handled = true;
            };
            base.OnStartup(e);
        }
    }
}


