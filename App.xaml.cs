using System;
using System.Windows;

namespace Optica
{
    public partial class App : Application
    {
        public App()
        {
            // Cualquier excepción en el hilo de UI
            this.DispatcherUnhandledException += (s, e) =>
            {
                MessageBox.Show(e.Exception.ToString(), "Error UI no controlado",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                e.Handled = true; // evita que se cierre la app
            };

            // Cualquier excepción en otros hilos / dominios
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                MessageBox.Show(e.ExceptionObject.ToString(), "Error no controlado (dominio)",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            };
        }
    }
}
