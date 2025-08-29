using System;
using System.Data;
using System.Data.SQLite;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Optica
{
    public partial class HistorialWindow : Window
    {
        private readonly string conexion = "Data Source=optica.db;Version=3;";
        private readonly DispatcherTimer _cedulaTimer;

        public HistorialWindow()
        {
            InitializeComponent();

            // Debounce para no consultar por cada tecla
            _cedulaTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
            _cedulaTimer.Tick += CedulaTimer_Tick;

            // Estado inicial
            SetFiltrosHabilitados(false);
        }

        private void SetFiltrosHabilitados(bool habilitar)
        {
            dpDesde.IsEnabled = habilitar;
          
            if (!habilitar)
            {
                dpDesde.SelectedDate = null;
            }
        }

        // Mientras escribes cédula
        private void TxtCedula_TextChanged(object sender, TextChangedEventArgs e)
        {
            _cedulaTimer.Stop();
            _cedulaTimer.Start();
        }

        private void CedulaTimer_Tick(object? sender, EventArgs e)
        {
            _cedulaTimer.Stop();
            CargarClienteYHistorial();
        }

        private void CargarClienteYHistorial()
        {
            string cedula = txtCedula.Text.Trim();

            // Limpieza básica
            if (string.IsNullOrWhiteSpace(cedula))
            {
                txtNombre.Text = "";
                txtTelefono.Text = "";
                dgHistorial.ItemsSource = null;
                SetFiltrosHabilitados(false);
                return;
            }

            using (var con = new SQLiteConnection(conexion))
            {
                con.Open();

                // Buscar cliente
                using (var cmd = new SQLiteCommand("SELECT Nombre, Telefono FROM Cliente WHERE  DocumentoFK= @cedula", con))
                {
                    cmd.Parameters.AddWithValue("@cedula", cedula);

                    using (var dr = cmd.ExecuteReader())
                    {
                        if (dr.Read())
                        {
                            txtNombre.Text = dr["Nombre"]?.ToString();
                            txtTelefono.Text = dr["Telefono"]?.ToString();
                            SetFiltrosHabilitados(true); // <--- HABILITA FECHA Y BOTÓN
                        }
                        else
                        {
                            txtNombre.Text = "";
                            txtTelefono.Text = "";
                            dgHistorial.ItemsSource = null;
                            SetFiltrosHabilitados(false);
                            return; // No hay cliente => no seguimos
                        }
                    }
                }

                // Cargar historial completo (sin filtro fecha aún)
                CargarHistorial(null);
            }
        }

        // Cambias la fecha del DatePicker
        private void DpDesde_SelectedDateChanged(object sender, SelectionChangedEventArgs e)
        {
            CargarHistorial(dpDesde.SelectedDate);
        }

        // Botón Buscar (opcional)
        private void BtnBuscar_Click(object sender, RoutedEventArgs e)
        {
            CargarHistorial(dpDesde.SelectedDate);
        }

        private void CargarHistorial(DateTime? fechaDesde)
        {
            string cedula = txtCedula.Text.Trim();
            if (string.IsNullOrEmpty(cedula)) return;

            using (var con = new SQLiteConnection(conexion))
            {
                con.Open();

                string query = @"SELECT 
                                    date(FechaRegistro) AS FechaRegistro,
                                    ODEsfera, ODCilindro, ODEje, ODAdicion,
                                    OIEsfera, OICilindro, OIEje, OIAdicion, Observaciones
                                 FROM HistoriaClinica
                                 WHERE DocumentoFK = @cedula";

                if (fechaDesde.HasValue)
                    query += " AND date(FechaRegistro) >= date(@fechaDesde)";

                query += " ORDER BY date(FechaRegistro) DESC";

                using (var cmd = new SQLiteCommand(query, con))
                {
                    cmd.Parameters.AddWithValue("@cedula", cedula);
                    if (fechaDesde.HasValue)
                        cmd.Parameters.AddWithValue("@fechaDesde", fechaDesde.Value.ToString("yyyy-MM-dd"));

                    using (var da = new SQLiteDataAdapter(cmd))
                    {
                        var dt = new DataTable();
                        da.Fill(dt);
                        dgHistorial.ItemsSource = dt.DefaultView;
                    }
                }
            }
        }
    }
}
