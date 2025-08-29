using System;
using System.Data;
using System.Data.SQLite;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Optica.Views
{
    public partial class AgendarCitaDialog : Window
    {
        private readonly string _dbPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "optica.db");
        private string ConnStr => $"Data Source={_dbPath};Version=3;";

        public AgendarCitaDialog(DateTime? fechaPreseleccionada = null, TimeSpan? horaPreseleccionada = null)
        {
            InitializeComponent();
            EnsureSchema();
            LoadBlackoutDates();

            var pre = fechaPreseleccionada ?? DateTime.Today;
            if (IsNonWorking(pre)) pre = NextWorking(pre);
            DpFecha.SelectedDate = pre;

            CmbHoraInicio.Items.Clear();
            var start = new TimeSpan(8, 0, 0);
            var end = new TimeSpan(19, 0, 0);
            for (var t = start; t <= end; t = t.Add(TimeSpan.FromMinutes(30)))
                CmbHoraInicio.Items.Add(t.ToString(@"hh\:mm"));

            if (horaPreseleccionada.HasValue)
                CmbHoraInicio.SelectedItem = horaPreseleccionada.Value.ToString(@"hh\:mm");
        }

        // Expuestos
        public DateTime? FechaSeleccionada => DpFecha.SelectedDate;
        public TimeSpan? HoraInicio
        {
            get
            {
                var txt = CmbHoraInicio?.SelectedItem?.ToString();
                if (string.IsNullOrWhiteSpace(txt)) return null;
                return TimeSpan.ParseExact(txt, @"hh\:mm", CultureInfo.InvariantCulture);
            }
        }
        public string Cedula => TxtCedula?.Text?.Trim() ?? "";
        public string Nombre => TxtNombre?.Text?.Trim() ?? "";
        public string Telefono => TxtTelefono?.Text?.Trim() ?? "";
        public string Observaciones => TxtObs?.Text?.Trim() ?? "";
        public string Edad => TxtEdad?.Text?.Trim() ?? "";
        public string Antecedentes => TxtAntecedentes?.Text?.Trim() ?? "";

        private void EnsureSchema()
        {
            using var con = new SQLiteConnection(ConnStr);
            con.Open();
            using var cmd = con.CreateCommand();
            cmd.CommandText = @"
CREATE TABLE IF NOT EXISTS Cliente (
    Documento   TEXT PRIMARY KEY,
    Nombre      TEXT NOT NULL,
    Antecedentes TEXT,
    Edad        TEXT,
    Telefono    TEXT
);
CREATE TABLE IF NOT EXISTS Cita (
    Id          TEXT PRIMARY KEY,
    Fecha_Hora  TEXT NOT NULL,
    Estado      TEXT,
    Observaciones TEXT
);
CREATE TABLE IF NOT EXISTS Documento_Cita (
    IdDocCita   TEXT PRIMARY KEY,
    DocumentoFK TEXT NOT NULL,
    IdCitaFK    TEXT NOT NULL,
    FOREIGN KEY (DocumentoFK) REFERENCES Cliente (Documento),
    FOREIGN KEY (IdCitaFK) REFERENCES Cita (Id)
);
CREATE TABLE IF NOT EXISTS DiaNoHabil(
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Fecha TEXT NOT NULL UNIQUE,
    Motivo TEXT,
    CreadoEn TEXT NOT NULL DEFAULT (datetime('now'))
);";
            cmd.ExecuteNonQuery();

            try
            {
                using var cmd2 = con.CreateCommand();
                cmd2.CommandText = @"
CREATE UNIQUE INDEX IF NOT EXISTS uq_cita_fecha_activa
ON Cita(Fecha_Hora)
WHERE Estado IS NULL OR Estado <> 'Cancelada';";
                cmd2.ExecuteNonQuery();
            }
            catch { }
        }

        private void LoadBlackoutDates()
        {
            DpFecha.BlackoutDates.Clear();
            var from = DateTime.Today.AddYears(-1);
            var to = DateTime.Today.AddYears(1);
            for (var d = from.Date; d <= to.Date; d = d.AddDays(1))
                if (d.DayOfWeek == DayOfWeek.Sunday)
                    DpFecha.BlackoutDates.Add(new CalendarDateRange(d));

            using var con = new SQLiteConnection(ConnStr);
            con.Open();
            using var cmd = con.CreateCommand();
            cmd.CommandText = "SELECT Fecha FROM DiaNoHabil";
            using var rd = cmd.ExecuteReader();
            while (rd.Read())
                if (DateTime.TryParse(rd["Fecha"]?.ToString(), out var d))
                    DpFecha.BlackoutDates.Add(new CalendarDateRange(d.Date));
        }

        private bool IsNonWorking(DateTime d)
        {
            if (d.DayOfWeek == DayOfWeek.Sunday) return true;
            using var con = new SQLiteConnection(ConnStr);
            con.Open();
            using var cmd = con.CreateCommand();
            cmd.CommandText = "SELECT COUNT(1) FROM DiaNoHabil WHERE date(Fecha)=@f";
            cmd.Parameters.Add("@f", DbType.String).Value = d.ToString("yyyy-MM-dd");
            var c = (long)cmd.ExecuteScalar();
            return c > 0;
        }
        private DateTime NextWorking(DateTime d)
        {
            do { d = d.AddDays(1); } while (IsNonWorking(d));
            return d;
        }

        private void Buscar_Click(object sender, RoutedEventArgs e) => BuscarCliente();
        private void TxtCedula_KeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) BuscarCliente(); }

        private void BuscarCliente()
        {
            var doc = Cedula;
            if (string.IsNullOrEmpty(doc))
            {
                MessageBox.Show("Escribe el Documento para buscar.", "Aviso");
                return;
            }
            try
            {
                using var con = new SQLiteConnection(ConnStr);
                con.Open();
                using var cmd = con.CreateCommand();
                cmd.CommandText = "SELECT Nombre, Telefono, Edad, Antecedentes FROM Cliente WHERE Documento=@d";
                cmd.Parameters.Add("@d", DbType.String).Value = doc;
                using var rd = cmd.ExecuteReader();
                if (rd.Read())
                {
                    TxtNombre.Text = rd["Nombre"]?.ToString();
                    TxtTelefono.Text = rd["Telefono"]?.ToString();
                    TxtEdad.Text = rd["Edad"]?.ToString();
                    TxtAntecedentes.Text = rd["Antecedentes"]?.ToString();
                }
                else
                {
                    TxtNombre.Clear(); TxtTelefono.Clear(); TxtEdad.Clear(); TxtAntecedentes.Clear();
                    MessageBox.Show("Cliente no encontrado. Ingresa los datos para crearlo.");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error consultando cliente: " + ex.Message, "Error");
            }
        }

        private void Aceptar_Click(object sender, RoutedEventArgs e)
        {
            if (FechaSeleccionada == null || HoraInicio == null) { MessageBox.Show("Selecciona fecha y hora."); return; }
            if (IsNonWorking(FechaSeleccionada.Value)) { MessageBox.Show("Día no hábil."); return; }
            DialogResult = true; Close();
        }

        private void Cancelar_Click(object sender, RoutedEventArgs e) { DialogResult = false; Close(); }
    }
}
