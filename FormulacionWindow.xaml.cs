using System;
using System.Data.SQLite;
using System.Windows;

namespace Optica
{
    public partial class FormulacionWindow : Window
    {
        private string connectionString = "Data Source=optica.db;Version=3;";

        public FormulacionWindow()
        {
            InitializeComponent();
            CrearTablasSiNoExisten();
        }

        private void CrearTablasSiNoExisten()
        {
            using (var connection = new SQLiteConnection(connectionString))
            {
                connection.Open();

                string queryCliente = @"
                CREATE TABLE IF NOT EXISTS Cliente (
                    Cedula TEXT PRIMARY KEY,
                    Nombre TEXT NOT NULL,
                    FechaNacimiento DATE,
                    Telefono TEXT
                );";

                string queryHistoria = @"
                CREATE TABLE IF NOT EXISTS HistoriaClinica (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Cedula TEXT NOT NULL,
                    FechaRegistro DATE DEFAULT (DATE('now')),
                    ODEsfera TEXT,
                    ODCilindro TEXT,
                    ODEje TEXT,
                    ODAdicion TEXT,
                    OIEsfera TEXT,
                    OICilindro TEXT,
                    OIEje TEXT,
                    OIAdicion TEXT,
                    Observaciones TEXT,
                    FOREIGN KEY (Cedula) REFERENCES Cliente(Cedula) 
                        ON DELETE CASCADE ON UPDATE CASCADE
                );";

                using (var cmd = new SQLiteCommand(queryCliente, connection))
                    cmd.ExecuteNonQuery();

                using (var cmd = new SQLiteCommand(queryHistoria, connection))
                    cmd.ExecuteNonQuery();
            }
        }

        private void txtCedula_LostFocus(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtCedula.Text)) return;

            using (var connection = new SQLiteConnection(connectionString))
            {
                connection.Open();

                // 1) Cargar datos del cliente
                string queryCliente = @"SELECT * FROM Cliente WHERE Cedula=@Cedula;";
                using (var cmdCliente = new SQLiteCommand(queryCliente, connection))
                {
                    cmdCliente.Parameters.AddWithValue("@Cedula", txtCedula.Text);
                    using (var reader = cmdCliente.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            txtNombre.Text = reader["Nombre"]?.ToString();
                            txtTelefono.Text = reader["Telefono"]?.ToString();

                            if (DateTime.TryParse(reader["FechaNacimiento"]?.ToString(), out DateTime fechaNac))
                            {
                                dpFechaNacimiento.SelectedDate = fechaNac;
                                txtEdad.Text = CalcularEdad(fechaNac);
                            }
                            else
                            {
                                dpFechaNacimiento.SelectedDate = null;
                                txtEdad.Text = "";
                            }
                        }
                        else
                        {
                            MessageBox.Show("Cliente no encontrado, ingrese los datos nuevos.", "Aviso");
                            txtNombre.Clear();
                            txtTelefono.Clear();
                            dpFechaNacimiento.SelectedDate = null;
                            txtEdad.Text = "";
                        }
                    }
                }

                // 2) Cargar última historia clínica
                string queryHistoria =@"
                SELECT *
                FROM HistoriaClinica
                WHERE Id = (
                    SELECT MAX(Id)
                    FROM HistoriaClinica
                    WHERE Cedula = @Cedula
                );";

                using (var cmdHistoria = new SQLiteCommand(queryHistoria, connection))
                {
                    cmdHistoria.Parameters.AddWithValue("@Cedula", txtCedula.Text);
                    using (var reader = cmdHistoria.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            txtODEsfera.Text = reader["ODEsfera"]?.ToString();
                            txtODCilindro.Text = reader["ODCilindro"]?.ToString();
                            txtODEje.Text = reader["ODEje"]?.ToString();
                            txtODAdicion.Text = reader["ODAdicion"]?.ToString();

                            txtOIEsfera.Text = reader["OIEsfera"]?.ToString();
                            txtOICilindro.Text = reader["OICilindro"]?.ToString();
                            txtOIEje.Text = reader["OIEje"]?.ToString();
                            txtOIAdicion.Text = reader["OIAdicion"]?.ToString();

                            txtObservaciones.Text = reader["Observaciones"]?.ToString();

                            DateTime fechaReg;
                            if (DateTime.TryParse(reader["FechaRegistro"]?.ToString(), out fechaReg))
                                lblUltimaActualizacion.Content = "Última actualización: " + fechaReg.ToString("dd/MM/yyyy");
                            else
                                lblUltimaActualizacion.Content = "Última actualización: (desconocida)";
                        }
                        else
                        {
                            // Sin historial
                            txtODEsfera.Clear();
                            txtODCilindro.Clear();
                            txtODEje.Clear();
                            txtODAdicion.Clear();
                            txtOIEsfera.Clear();
                            txtOICilindro.Clear();
                            txtOIEje.Clear();
                            txtOIAdicion.Clear();
                            txtObservaciones.Clear();
                            lblUltimaActualizacion.Content = "Sin historial registrado.";
                        }
                    }
                }
            }
        }

        private void BtnGuardar_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtCedula.Text) || string.IsNullOrWhiteSpace(txtNombre.Text))
            {
                MessageBox.Show("Debe ingresar al menos la cédula y el nombre.", "Error",
                                MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            using (var connection = new SQLiteConnection(connectionString))
            {
                connection.Open();

                // 1) Insertar/actualizar Cliente
                string upsertCliente = @"
                    INSERT INTO Cliente (Cedula, Nombre, FechaNacimiento, Telefono)
                    VALUES (@Cedula, @Nombre, @FechaNacimiento, @Telefono)
                    ON CONFLICT(Cedula) DO UPDATE SET
                        Nombre=excluded.Nombre,
                        FechaNacimiento=excluded.FechaNacimiento,
                        Telefono=excluded.Telefono;";
                using (var cmd = new SQLiteCommand(upsertCliente, connection))
                {
                    cmd.Parameters.AddWithValue("@Cedula", txtCedula.Text);
                    cmd.Parameters.AddWithValue("@Nombre", txtNombre.Text);
                    cmd.Parameters.AddWithValue("@FechaNacimiento", dpFechaNacimiento.SelectedDate?.ToString("yyyy-MM-dd"));
                    cmd.Parameters.AddWithValue("@Telefono", txtTelefono.Text);
                    cmd.ExecuteNonQuery();
                }

                // 2) Insertar nueva HistoriaClinica (nunca se sobreescribe)
                string insertHistoria = @"
                    INSERT INTO HistoriaClinica
                    (Cedula, FechaRegistro, ODEsfera, ODCilindro, ODEje, ODAdicion,
                     OIEsfera, OICilindro, OIEje, OIAdicion, Observaciones)
                    VALUES
                    (@Cedula, DATE('now'), @ODEsfera, @ODCilindro, @ODEje, @ODAdicion,
                     @OIEsfera, @OICilindro, @OIEje, @OIAdicion, @Observaciones);";
                using (var cmd = new SQLiteCommand(insertHistoria, connection))
                {
                    cmd.Parameters.AddWithValue("@Cedula", txtCedula.Text);

                    cmd.Parameters.AddWithValue("@ODEsfera", txtODEsfera.Text);
                    cmd.Parameters.AddWithValue("@ODCilindro", txtODCilindro.Text);
                    cmd.Parameters.AddWithValue("@ODEje", txtODEje.Text);
                    cmd.Parameters.AddWithValue("@ODAdicion", txtODAdicion.Text);

                    cmd.Parameters.AddWithValue("@OIEsfera", txtOIEsfera.Text);
                    cmd.Parameters.AddWithValue("@OICilindro", txtOICilindro.Text);
                    cmd.Parameters.AddWithValue("@OIEje", txtOIEje.Text);
                    cmd.Parameters.AddWithValue("@OIAdicion", txtOIAdicion.Text);

                    cmd.Parameters.AddWithValue("@Observaciones", txtObservaciones.Text);
                    cmd.ExecuteNonQuery();
                }
            }

            MessageBox.Show("Información guardada correctamente.", "Éxito");
            this.Close();
        }

        private void BtnCancelar_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        // Edad detallada: X años, Y meses, Z días
        private string CalcularEdad(DateTime fechaNacimiento)
        {
            DateTime hoy = DateTime.Today;

            int anios = hoy.Year - fechaNacimiento.Year;
            int meses = hoy.Month - fechaNacimiento.Month;
            int dias = hoy.Day - fechaNacimiento.Day;

            if (dias < 0)
            {
                meses--;
                dias += DateTime.DaysInMonth(hoy.Year, (hoy.Month == 1 ? 12 : hoy.Month - 1));
            }

            if (meses < 0)
            {
                anios--;
                meses += 12;
            }

            return $"{anios} años {meses} meses {dias} días";
        }

    }
}
