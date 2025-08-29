using Optica.Views;
using System;
using System.Windows;

namespace Optica
{
    public partial class GeneralWindow : Window
    {
        private string usuarioLogueado;
        public GeneralWindow(string usuarioNombre)
        {
            InitializeComponent();
            usuarioLogueado = usuarioNombre;
        }

        // ================== EVENTO BOTÓN USUARIO ==================
        private void BtnUsuario_Click(object sender, RoutedEventArgs e)
        {
            UserMenu.IsOpen = !UserMenu.IsOpen;
        }

        // ================== BOTONES DEL MENÚ USUARIO ==================
        private void BtnPerfil_Click(object sender, RoutedEventArgs e)
        {
            MessageBox.Show("Perfil de usuario en construcción...");
        }

        private void BtnConfig_Click(object sender, RoutedEventArgs e)
        {
            MessageBox.Show("Configuración en construcción...");
        }
        private void BtnSalir_Click(object sender, RoutedEventArgs e)
        {
            // Abrir ventana de login
            LoginWindow login = new LoginWindow();
            login.Show();

            // Cerrar ventana actual
            this.Close();
        }

        private void BtnFacturacion_Click(object sender, RoutedEventArgs e)
        {
            FacturaWindow factura = new FacturaWindow();
            factura.ShowDialog();
        }

      

        private void BtnAgenda_Click(object sender, RoutedEventArgs e)
        {
            AgendaWindow agenda = new AgendaWindow();
            agenda.ShowDialog();
        }
        private void BtnInventario_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                InventarioWindow inventario = new InventarioWindow();
                inventario.ShowDialog();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al abrir Inventario: " + ex.Message);
            }
        }

        private void BtnHistorial_Click(object sender, RoutedEventArgs e)
        {
            HistorialWindow historial = new HistorialWindow();
            historial.ShowDialog();
        }

        private void BtnReportes_Click(object sender, RoutedEventArgs e)
        {
            //  ReportesWindow reportes = new ReportesWindow();
            //reportes.ShowDialog();
        }

        
    }
}
