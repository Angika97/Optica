using System;
using System.Data.Entity.Core.Common.CommandTrees.ExpressionBuilder;
using System.Data.SQLite;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Optica
{
    public partial class LoginWindow : Window
    {
        string connectionString;

        public LoginWindow()
        {
            InitializeComponent();

            // Construir ruta absoluta hacia optica.db
            string dbPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "optica.db");

           

            connectionString = $"Data Source={dbPath};Version=3;";
        }



        private void BtnIngresar_Click(object sender, RoutedEventArgs e)
        {
            string usuario = txtUsuario.Text.Trim();
            string clave = txtClave.Password.Trim();

            using (var conn = new SQLiteConnection(connectionString))
            {
                try
                {
                    conn.Open();

                    // Traer Rol y Nombre
                    string query = "SELECT IdRol, Nombre FROM Usuarios WHERE Usuario = @Usuario AND Clave = @Clave";

                    using (var cmd = new SQLiteCommand(query, conn))
                    {
                        cmd.Parameters.AddWithValue("@Usuario", usuario);
                        cmd.Parameters.AddWithValue("@Clave", clave);

                        using (var reader = cmd.ExecuteReader())
                        {
                            if (reader.Read()) // ✅ Si existe el usuario
                            {
                                int rol = reader.GetInt32(0);     // IdRol
                                string nombre = reader.GetString(1); // Nombre

                                if (rol == 1) // Rol Administrador
                                {
                                    MainWindow main = new MainWindow(nombre);
                                    main.Show();
                                }
                                else if (rol == 2) // Rol Empleado
                                {
                                    GeneralWindow main2 = new GeneralWindow(nombre);
                                    main2.Show();
                                }

                                this.Close();
                            }
                            else
                            {
                                MessageBox.Show("Usuario o clave incorrectos ❌", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Error: {ex.Message}", "SQLite", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private async void MostrarToast(string mensaje)
        {
            var toast = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(76, 175, 80)),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(15),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 20, 0, 0),
                Child = new TextBlock
                {
                    Text = mensaje,
                    Foreground = Brushes.White,
                    FontSize = 16,
                    FontWeight = FontWeights.Bold,
                    HorizontalAlignment = HorizontalAlignment.Center
                }
            };

            (this.Content as Grid)?.Children.Add(toast);

            await Task.Delay(2000); // esperar 2 seg
            (this.Content as Grid)?.Children.Remove(toast);
        }
    }
}
