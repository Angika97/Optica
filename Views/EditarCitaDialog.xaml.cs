using System;
using System.Data;
using System.Data.SQLite;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace Optica.Views
{
    public partial class EditarCitaDialog : Window
    {
        private readonly string _dbPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "optica.db");
        private string ConnStr => $"Data Source={_dbPath};Version=3;";
        private readonly string _citaId;

        public EditarCitaDialog(string citaId)
        {
            InitializeComponent();
            _citaId = citaId;
            EnsureSchema();

            CmbHora.Items.Clear();
            var start = new TimeSpan(8, 0, 0);
            var end = new TimeSpan(19, 0, 0);
            for (var t = start; t <= end; t = t.Add(TimeSpan.FromMinutes(30)))
                CmbHora.Items.Add(t.ToString(@"hh\:mm"));

            LoadBlackoutDates();
            Cargar();
        }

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

        private void Cargar()
        {
            using var con = new SQLiteConnection(ConnStr);
            con.Open();

            using var cmd = con.CreateCommand();
            cmd.CommandText = @"
SELECT c.Id, c.Fecha_Hora, c.Estado, c.Observaciones,
       cli.Documento, cli.Nombre, cli.Telefono
FROM Cita c
LEFT JOIN Documento_Cita dc ON dc.IdCitaFK = c.Id
LEFT JOIN Cliente cli ON cli.Documento = dc.DocumentoFK
WHERE c.Id=@id";
            cmd.Parameters.Add("@id", DbType.String).Value = _citaId;

            using var rd = cmd.ExecuteReader();
            if (!rd.Read())
            {
                MessageBox.Show("Cita no encontrada");
                Close();
                return;
            }

            var fh = DateTime.ParseExact(rd["Fecha_Hora"].ToString(), "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            DpFecha.SelectedDate = fh.Date;
            CmbHora.SelectedItem = fh.ToString("HH:mm");

            TxtDocumento.Text = rd["Documento"]?.ToString() ?? "";
            TxtNombre.Text = rd["Nombre"]?.ToString() ?? "";
            TxtObs.Text = rd["Observaciones"]?.ToString() ?? "";
        }

        private void Guardar_Click(object sender, RoutedEventArgs e)
        {
            if (DpFecha.SelectedDate == null || CmbHora.SelectedItem == null)
            {
                MessageBox.Show("Selecciona fecha y hora.");
                return;
            }

            var fecha = DpFecha.SelectedDate.Value.Date;
            if (IsNonWorking(fecha))
            {
                MessageBox.Show("Día no hábil.");
                return;
            }

            var horaTxt = CmbHora.SelectedItem.ToString();
            var hora = TimeSpan.ParseExact(horaTxt, @"hh\:mm", CultureInfo.InvariantCulture);
            var fechaHora = fecha.Add(hora);

            using var con = new SQLiteConnection(ConnStr);
            con.Open();

            // conflicto
            using (var cmd = con.CreateCommand())
            {
                cmd.CommandText = "SELECT COUNT(1) FROM Cita WHERE datetime(Fecha_Hora)=@fh AND Id<>@id AND (Estado IS NULL OR Estado<>'Cancelada')";
                cmd.Parameters.Add("@fh", DbType.String).Value = fechaHora.ToString("yyyy-MM-dd HH:mm");
                cmd.Parameters.Add("@id", DbType.String).Value = _citaId;
                var c = (long)cmd.ExecuteScalar();
                if (c > 0)
                {
                    MessageBox.Show("Ya existe una cita en esa fecha y hora.");
                    return;
                }
            }

            var obs = TxtObs.Text?.Trim();

            try
            {
                using var tx = con.BeginTransaction();
                using (var cmd = con.CreateCommand())
                {
                    cmd.CommandText = @"UPDATE Cita SET Fecha_Hora=@fh, Observaciones=@obs WHERE Id=@id";
                    cmd.Parameters.Add("@fh", DbType.String).Value = fechaHora.ToString("yyyy-MM-dd HH:mm");
                    cmd.Parameters.Add("@obs", DbType.String).Value = string.IsNullOrWhiteSpace(obs) ? (object)DBNull.Value : obs;
                    cmd.Parameters.Add("@id", DbType.String).Value = _citaId;
                    cmd.ExecuteNonQuery();
                }
                tx.Commit();
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error guardando cambios: " + ex.Message, "Error");
            }
        }

        private void CancelarCita_Click(object sender, RoutedEventArgs e)
        {
            var r = MessageBox.Show("¿Eliminar esta cita?", "Cancelar cita", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (r != MessageBoxResult.Yes) return;

            try
            {
                using var con = new SQLiteConnection(ConnStr);
                con.Open();
                using var tx = con.BeginTransaction();

                using (var cmd = con.CreateCommand())
                {
                    cmd.CommandText = "DELETE FROM Documento_Cita WHERE IdCitaFK=@id";
                    cmd.Parameters.Add("@id", DbType.String).Value = _citaId;
                    cmd.ExecuteNonQuery();
                }
                using (var cmd = con.CreateCommand())
                {
                    cmd.CommandText = "DELETE FROM Cita WHERE Id=@id";
                    cmd.Parameters.Add("@id", DbType.String).Value = _citaId;
                    cmd.ExecuteNonQuery();
                }

                tx.Commit();
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error cancelando la cita: " + ex.Message, "Error");
            }
        }

        private void Cerrar_Click(object sender, RoutedEventArgs e) { DialogResult = false; Close(); }
    }
}
