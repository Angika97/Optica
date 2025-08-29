using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Data;
using System.Data.SQLite; // NuGet: System.Data.SQLite.Core
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Optica.Views
{
    public partial class AgendaWindow : Window, INotifyPropertyChanged
    {
        // ===== Config de grilla (coinciden con tu XAML) =====
        private const int StartHour = 8;       // 8 AM
        private const int EndHour = 20;        // 8 PM (12 horas visibles)
        private const int SlotMinutes = 30;    // tamaño de bloque
        private const double RowHeight = 64.0; // coincide con tus filas de 64

        // ===== Estado =====
        private DateTime _selectedDate;
        private DateTime _weekStart; // lunes de la semana
        private double _weekColumnWidth = 140.0;

        // Drag
        private bool _isDragging = false;
        private Point _dragStartPoint;
        private double _dragStartTop;
        private double _dragStartLeft;
        private AppointmentCardVM _dragTarget;
        private DateTime _dragStartDateTime;

        // Búsqueda
        private string _currentSearch = "";

        // DB
        private string DbPath => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "optica.db");
        private string ConnStr => $"Data Source={DbPath};Version=3;";

        public event PropertyChangedEventHandler PropertyChanged;
        private void OnPropertyChanged(string n) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));

        public AgendaWindow()
        {
            InitializeComponent();
            EnsureSchema();

            Loaded += AgendaWindow_Loaded;

            // Reflujos ante cambios de tamaño
            WeekScroll.SizeChanged += (s, e) =>
            {
                _weekColumnWidth = Math.Max(100, WeekScroll.ActualWidth / 7.0);
                ReflowPositions();
            };
            DayScroll.SizeChanged += (s, e) => ReflowPositions();

            // Línea de ahora cada minuto
            var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
            timer.Tick += (s, e) => UpdateNowLine();
            timer.Start();
        }

        // ================== PROPS ENLAZADAS ==================
        private bool _isWeekView = true;
        public bool IsWeekView
        {
            get => _isWeekView;
            set { _isWeekView = value; OnPropertyChanged(nameof(IsWeekView)); RefreshVisible(); }
        }

        private string _currentRangeTitle;
        public string CurrentRangeTitle
        {
            get => _currentRangeTitle;
            set { _currentRangeTitle = value; OnPropertyChanged(nameof(CurrentRangeTitle)); }
        }

        private DayHeaderVM _currentDayHeader;
        public DayHeaderVM CurrentDayHeader
        {
            get => _currentDayHeader;
            set { _currentDayHeader = value; OnPropertyChanged(nameof(CurrentDayHeader)); }
        }

        private Thickness _nowLineMargin;
        public Thickness NowLineMargin
        {
            get => _nowLineMargin;
            set { _nowLineMargin = value; OnPropertyChanged(nameof(NowLineMargin)); }
        }

        private int _todayAppointmentsCount;
        public int TodayAppointmentsCount
        {
            get => _todayAppointmentsCount;
            set { _todayAppointmentsCount = value; OnPropertyChanged(nameof(TodayAppointmentsCount)); }
        }

        // Colecciones para tu XAML
        public ObservableCollection<DayHeaderVM> Days { get; } = new();
        public ObservableCollection<OverlayRectVM> WeekOverlays { get; } = new();
        public ObservableCollection<OverlayRectVM> DayOverlays { get; } = new();
        public ObservableCollection<AppointmentCardVM> Appointments { get; } = new();    // semana
        public ObservableCollection<AppointmentCardVM> DayAppointments { get; } = new(); // día

        // Fuentes de datos internas
        private readonly List<AppointmentCardVM> _appointmentsWeekSource = new();
        private List<AppointmentCardVM> _viewSource = new(); // filtrada por búsqueda

        private HashSet<DateTime> _nonWorkingFromDbWeek = new();

        // ================== CARGA INICIAL ==================
        private void AgendaWindow_Loaded(object sender, RoutedEventArgs e)
        {
            _selectedDate = DateTime.Today;
            Cal.SelectedDate = _selectedDate;
            _weekStart = GetMonday(_selectedDate);

            BuildDays();
            LoadNonWorkingForWeek();
            LoadWeekFromDb();
            UpdateTodayCounter();
            UpdateNowLine();
            ApplySearch(); // para inicializar _viewSource
        }

        private static DateTime GetMonday(DateTime d)
        {
            int diff = (7 + (d.DayOfWeek - DayOfWeek.Monday)) % 7;
            return d.AddDays(-diff).Date;
        }

        private void BuildDays()
        {
            Days.Clear();
            var culture = new CultureInfo("es-CO");
            for (int i = 0; i < 7; i++)
            {
                var d = _weekStart.AddDays(i);
                Days.Add(new DayHeaderVM
                {
                    Date = d,
                    NombreCorto = culture.DateTimeFormat.GetAbbreviatedDayName(d.DayOfWeek).ToUpperInvariant(),
                    DiaNumero = d.ToString("dd"),
                    NombreLargo = $"{culture.DateTimeFormat.GetDayName(d.DayOfWeek)} {d:dd} de {culture.DateTimeFormat.GetMonthName(d.Month)}"
                });
            }
            var fin = _weekStart.AddDays(6);
            CurrentRangeTitle = $"Semana {_weekStart:dd MMM} – {fin:dd MMM yyyy}";

            CurrentDayHeader = new DayHeaderVM
            {
                Date = _selectedDate,
                NombreLargo = $"{culture.DateTimeFormat.GetDayName(_selectedDate.DayOfWeek)} {_selectedDate:dd} de {culture.DateTimeFormat.GetMonthName(_selectedDate.Month)}",
                DiaNumero = _selectedDate.ToString("dd")
            };
        }

        // ================== ESQUEMA DB ==================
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
            catch { /* si hay duplicados previos, no reventar la app */ }
        }

        // ================== NO HÁBILES / OVERLAYS ==================
        private void LoadNonWorkingForWeek()
        {
            _nonWorkingFromDbWeek.Clear();
            var ini = _weekStart.Date;
            var fin = _weekStart.AddDays(7).Date;

            using (var con = new SQLiteConnection(ConnStr))
            {
                con.Open();
                using var cmd = con.CreateCommand();
                cmd.CommandText = "SELECT Fecha FROM DiaNoHabil WHERE date(Fecha)>=@i AND date(Fecha)<@f";
                cmd.Parameters.Add("@i", DbType.String).Value = ini.ToString("yyyy-MM-dd");
                cmd.Parameters.Add("@f", DbType.String).Value = fin.ToString("yyyy-MM-dd");
                using var rd = cmd.ExecuteReader();
                while (rd.Read())
                {
                    if (DateTime.TryParse(rd["Fecha"]?.ToString(), out var d))
                        _nonWorkingFromDbWeek.Add(d.Date);
                }
            }

            // Overlays en SEMANA
            WeekOverlays.Clear();
            var overlayBrush = TryFindResource("NonWorkingOverlay") as Brush ?? new SolidColorBrush(Color.FromArgb(82, 176, 176, 176));
            for (int i = 0; i < 7; i++)
            {
                var d = _weekStart.AddDays(i);
                if (d.DayOfWeek == DayOfWeek.Sunday || _nonWorkingFromDbWeek.Contains(d.Date))
                {
                    WeekOverlays.Add(new OverlayRectVM
                    {
                        Left = 3 + i * _weekColumnWidth,
                        Top = 0,
                        Width = _weekColumnWidth - 6,
                        Height = (EndHour - StartHour) * RowHeight,
                        Fill = overlayBrush
                    });
                }
            }

            // Overlays en DÍA
            DayOverlays.Clear();
            if (_selectedDate.DayOfWeek == DayOfWeek.Sunday || _nonWorkingFromDbWeek.Contains(_selectedDate.Date))
            {
                DayOverlays.Add(new OverlayRectVM
                {
                    Left = 0,
                    Top = 0,
                    Width = 2000,
                    Height = (EndHour - StartHour) * RowHeight,
                    Fill = overlayBrush
                });
            }

            // Blackouts en Calendar (para que se vea “deshabilitado” visualmente también)
            Cal.BlackoutDates.Clear();
            var from = DateTime.Today.AddYears(-1);
            var to = DateTime.Today.AddYears(1);
            for (var d = from.Date; d <= to.Date; d = d.AddDays(1))
                if (d.DayOfWeek == DayOfWeek.Sunday)
                    Cal.BlackoutDates.Add(new CalendarDateRange(d));
            foreach (var d in _nonWorkingFromDbWeek)
                Cal.BlackoutDates.Add(new CalendarDateRange(d));
        }

        private bool IsNonWorking(DateTime d)
        {
            if (d.DayOfWeek == DayOfWeek.Sunday) return true;
            if (_nonWorkingFromDbWeek.Contains(d.Date)) return true;

            // por si se consulta fuera de la semana visible
            using var con = new SQLiteConnection(ConnStr);
            con.Open();
            using var cmd = con.CreateCommand();
            cmd.CommandText = "SELECT COUNT(1) FROM DiaNoHabil WHERE date(Fecha)=@f";
            cmd.Parameters.Add("@f", DbType.String).Value = d.ToString("yyyy-MM-dd");
            var c = (long)cmd.ExecuteScalar();
            return c > 0;
        }

        // ================== CONSULTA DE SEMANA ==================
        private void LoadWeekFromDb()
        {
            _appointmentsWeekSource.Clear();

            var ini = _weekStart.Date;
            var fin = _weekStart.AddDays(7).Date;

            using var con = new SQLiteConnection(ConnStr);
            con.Open();
            using var cmd = con.CreateCommand();
            cmd.CommandText = @"
SELECT c.Id, c.Fecha_Hora, c.Estado, c.Observaciones,
       cli.Documento, cli.Nombre, cli.Telefono
FROM Cita c
LEFT JOIN Documento_Cita dc ON dc.IdCitaFK = c.Id
LEFT JOIN Cliente cli ON cli.Documento = dc.DocumentoFK
WHERE datetime(c.Fecha_Hora) >= @i AND datetime(c.Fecha_Hora) < @f
ORDER BY datetime(c.Fecha_Hora)";
            cmd.Parameters.Add("@i", DbType.String).Value = ini.ToString("yyyy-MM-dd 00:00");
            cmd.Parameters.Add("@f", DbType.String).Value = fin.ToString("yyyy-MM-dd 00:00");

            using var rd = cmd.ExecuteReader();
            while (rd.Read())
            {
                var id = rd["Id"].ToString();
                var fh = DateTime.ParseExact(rd["Fecha_Hora"].ToString(), "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
                var nom = rd["Nombre"]?.ToString() ?? "(Sin nombre)";
                var tel = rd["Telefono"]?.ToString() ?? "";
                var obs = rd["Observaciones"]?.ToString() ?? "";

                _appointmentsWeekSource.Add(MakeCard(id, fh, nom, servicio: "", tel, obs));
            }

            ApplySearch(); // para refrescar _viewSource
            ReflowPositions();
        }

        private AppointmentCardVM MakeCard(string id, DateTime fechaHora, string nombre, string servicio, string telefono, string obs)
        {
            var brush = new SolidColorBrush(Color.FromRgb(0x00, 0x96, 0x88)); // #009688 acorde a tu paleta
            return new AppointmentCardVM
            {
                Id = id,
                FechaHora = fechaHora,
                Nombre = nombre,
                Servicio = servicio,
                Telefono = telefono,
                Observaciones = obs,
                Color = brush,
                Tooltip = $"{nombre}\n{fechaHora:dddd dd/MM HH:mm}\n{telefono}".Trim()
            };
        }

        // ================== LAYOUT EN CANVAS ==================
        private void ReflowPositions()
        {
            Appointments.Clear();
            DayAppointments.Clear();

            foreach (var c in _viewSource)
            {
                // Semana
                var dayIndex = (int)Math.Floor((c.FechaHora.Date - _weekStart.Date).TotalDays);
                if (dayIndex >= 0 && dayIndex < 7)
                {
                    var mins = (c.FechaHora.Hour * 60 + c.FechaHora.Minute) - StartHour * 60;
                    var top = mins * RowHeight / 60.0;
                    var left = 3 + dayIndex * _weekColumnWidth;

                    Appointments.Add(new AppointmentCardVM(c) // copia para vista
                    {
                        Top = top,
                        Left = left,
                        Width = _weekColumnWidth - 6,
                        Height = RowHeight * (SlotMinutes / 60.0)
                    });
                }

                // Día
                if (c.FechaHora.Date == _selectedDate.Date)
                {
                    var mins = (c.FechaHora.Hour * 60 + c.FechaHora.Minute) - StartHour * 60;
                    var top = mins * RowHeight / 60.0;

                    DayAppointments.Add(new AppointmentCardVM(c)
                    {
                        Top = top,
                        Left = 0,
                        Width = 1000,
                        Height = RowHeight * (SlotMinutes / 60.0)
                    });
                }
            }
        }

        // ================== CONTADORES / “AHORA” ==================
        private void UpdateTodayCounter()
        {
            using var con = new SQLiteConnection(ConnStr);
            con.Open();
            using var cmd = con.CreateCommand();
            cmd.CommandText = "SELECT COUNT(1) FROM Cita WHERE date(Fecha_Hora)=@h";
            cmd.Parameters.Add("@h", DbType.String).Value = DateTime.Today.ToString("yyyy-MM-dd");
            TodayAppointmentsCount = Convert.ToInt32((long)cmd.ExecuteScalar());
        }

        private void UpdateNowLine()
        {
            // línea solo con fecha de hoy visible
            if (!IsWeekView && _selectedDate.Date != DateTime.Today.Date)
            {
                NowLineMargin = new Thickness(0, -10, 0, 0);
                return;
            }

            var now = DateTime.Now;
            var mins = (now.Hour * 60 + now.Minute) - StartHour * 60;
            var top = mins * RowHeight / 60.0 - 1;

            if (IsWeekView)
            {
                var idx = (int)Math.Floor((now.Date - _weekStart.Date).TotalDays);
                idx = Math.Max(0, Math.Min(6, idx));
                var left = 3 + idx * _weekColumnWidth;
                NowLineMargin = new Thickness(left, top, 0, 0);
            }
            else
            {
                NowLineMargin = new Thickness(0, top, 0, 0);
            }
        }

        // ================== BÚSQUEDA ==================
        private void ApplySearch()
        {
            var term = (_currentSearch ?? "").Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(term))
            {
                _viewSource = _appointmentsWeekSource.ToList();
            }
            else
            {
                _viewSource = _appointmentsWeekSource
                    .Where(a =>
                        (a.Nombre ?? "").ToLowerInvariant().Contains(term) ||
                        (a.Servicio ?? "").ToLowerInvariant().Contains(term) ||
                        (a.Telefono ?? "").ToLowerInvariant().Contains(term) ||
                        (a.Observaciones ?? "").ToLowerInvariant().Contains(term))
                    .ToList();
            }
            ReflowPositions();
        }

        // === Handlers enlazados desde XAML ===
        private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            _currentSearch = (sender as TextBox)?.Text ?? "";
            ApplySearch();
        }

        private void SearchBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                _currentSearch = (sender as TextBox)?.Text ?? "";
                ApplySearch();
            }
        }


        // ================== EVENTOS UI ==================
        public void SemanaToggle_Click(object sender, RoutedEventArgs e)
        {
            IsWeekView = true;
        }
        public void DiaToggle_Click(object sender, RoutedEventArgs e)
        {
            IsWeekView = false;
        }
        private void RefreshVisible()
        {
            BuildDays();
            LoadNonWorkingForWeek();
            LoadWeekFromDb();
            UpdateNowLine();
        }

        private void Cal_SelectedDatesChanged(object sender, SelectionChangedEventArgs e)
        {
            if (Cal.SelectedDate is DateTime d)
            {
                _selectedDate = d.Date;
                _weekStart = GetMonday(_selectedDate);
                RefreshVisible();      // reconstruye encabezados, overlays y citas
                UpdateNowLine();
            }
        }
        public void AgendarCita_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new AgendarCitaDialog(_selectedDate, null) { Owner = this };
            if (dlg.ShowDialog() == true)
            {
                GuardarNuevaCita(dlg);
                LoadWeekFromDb();
                UpdateTodayCounter();
            }
        }

        private void GuardarNuevaCita(AgendarCitaDialog dlg)
        {
            var fecha = dlg.FechaSeleccionada!.Value;
            var hora = dlg.HoraInicio!.Value;
            var fh = fecha.Date.Add(hora);

            if (IsNonWorking(fh.Date))
            {
                MessageBox.Show("No se puede agendar en día no hábil.");
                return;
            }

            using var con = new SQLiteConnection(ConnStr);
            con.Open();

            // conflicto
            using (var cmd = con.CreateCommand())
            {
                cmd.CommandText = "SELECT COUNT(1) FROM Cita WHERE datetime(Fecha_Hora)=@fh AND (Estado IS NULL OR Estado<>'Cancelada')";
                cmd.Parameters.Add("@fh", DbType.String).Value = fh.ToString("yyyy-MM-dd HH:mm");
                var c = (long)cmd.ExecuteScalar();
                if (c > 0) { MessageBox.Show("Ya existe una cita en esa fecha y hora."); return; }
            }

            var id = Guid.NewGuid().ToString("N");
            using var tx = con.BeginTransaction();
            using (var cmd = con.CreateCommand())
            {
                cmd.CommandText = "INSERT INTO Cita(Id,Fecha_Hora,Estado,Observaciones) VALUES(@id,@fh,NULL,@obs)";
                cmd.Parameters.Add("@id", DbType.String).Value = id;
                cmd.Parameters.Add("@fh", DbType.String).Value = fh.ToString("yyyy-MM-dd HH:mm");
                cmd.Parameters.Add("@obs", DbType.String).Value = string.IsNullOrWhiteSpace(dlg.Observaciones) ? (object)DBNull.Value : dlg.Observaciones;
                cmd.ExecuteNonQuery();
            }
            using (var cmd = con.CreateCommand())
            {
                cmd.CommandText = @"INSERT INTO Cliente(Documento,Nombre,Antecedentes,Edad,Telefono)
VALUES(@doc,@nom,@ant,@edad,@tel)
ON CONFLICT(Documento) DO UPDATE SET
    Nombre=excluded.Nombre, Antecedentes=excluded.Antecedentes, Edad=excluded.Edad, Telefono=excluded.Telefono";
                cmd.Parameters.Add("@doc", DbType.String).Value = dlg.Cedula;
                cmd.Parameters.Add("@nom", DbType.String).Value = dlg.Nombre;
                cmd.Parameters.Add("@ant", DbType.String).Value = string.IsNullOrWhiteSpace(dlg.Antecedentes) ? (object)DBNull.Value : dlg.Antecedentes;
                cmd.Parameters.Add("@edad", DbType.String).Value = string.IsNullOrWhiteSpace(dlg.Edad) ? (object)DBNull.Value : dlg.Edad;
                cmd.Parameters.Add("@tel", DbType.String).Value = string.IsNullOrWhiteSpace(dlg.Telefono) ? (object)DBNull.Value : dlg.Telefono;
                cmd.ExecuteNonQuery();
            }
            using (var cmd = con.CreateCommand())
            {
                cmd.CommandText = "INSERT INTO Documento_Cita(IdDocCita,DocumentoFK,IdCitaFK) VALUES(@idc,@doc,@id)";
                cmd.Parameters.Add("@idc", DbType.String).Value = Guid.NewGuid().ToString("N");
                cmd.Parameters.Add("@doc", DbType.String).Value = dlg.Cedula;
                cmd.Parameters.Add("@id", DbType.String).Value = id;
                cmd.ExecuteNonQuery();
            }
            tx.Commit();
        }

        // ================== DRAG & DROP ==================
        private void AppointmentCard_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is Border b && b.DataContext is AppointmentCardVM vm)
            {
                _isDragging = true;
                _dragTarget = vm;
                _dragStartPoint = e.GetPosition(this);
                _dragStartTop = vm.Top;
                _dragStartLeft = vm.Left;
                _dragStartDateTime = vm.FechaHora;
                b.CaptureMouse();
            }
        }

        private void AppointmentCard_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isDragging || _dragTarget == null) return;

            var p = e.GetPosition(this);
            var dx = p.X - _dragStartPoint.X;
            var dy = p.Y - _dragStartPoint.Y;

            // vertical
            var newTop = _dragStartTop + dy;
            newTop = Math.Max(0, Math.Min((EndHour - StartHour) * RowHeight, newTop));
            _dragTarget.Top = newTop;

            // horizontal SOLO en semana
            if (IsWeekView)
            {
                var minLeft = 3;
                var maxLeft = 3 + 6 * _weekColumnWidth;
                var newLeft = _dragStartLeft + dx;
                newLeft = Math.Max(minLeft, Math.Min(maxLeft, newLeft));
                _dragTarget.Left = newLeft;
            }
        }

        private void AppointmentCard_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!_isDragging || _dragTarget == null) return;
            _isDragging = false;
            if (sender is Border b) b.ReleaseMouseCapture();

            var dx = _dragTarget.Left - _dragStartLeft;
            var dy = _dragTarget.Top - _dragStartTop;
            var distance = Math.Sqrt(dx * dx + dy * dy);

            // click => editar
            if (distance < 3)
            {
                var dlg = new EditarCitaDialog(_dragTarget.Id) { Owner = this };
                if (dlg.ShowDialog() == true)
                {
                    LoadWeekFromDb();
                    UpdateTodayCounter();
                }
                return;
            }

            // redondeo al slot
            var minutesFromStart = _dragTarget.Top / RowHeight * 60.0;
            var mins = StartHour * 60 + (int)Math.Round(minutesFromStart / SlotMinutes) * SlotMinutes;
            var hour = mins / 60;
            var minute = mins % 60;

            DateTime newDate;
            if (IsWeekView)
            {
                // *** CLAVE: usar Floor para no saltar al siguiente día ***
                var index = (int)Math.Floor((_dragTarget.Left - 3) / _weekColumnWidth);
                index = Math.Max(0, Math.Min(6, index));
                newDate = _weekStart.AddDays(index);
            }
            else
            {
                newDate = _dragStartDateTime.Date;
            }

            if (IsNonWorking(newDate))
            {
                MessageBox.Show("No se pueden reprogramar citas a días no hábiles.");
                ReflowPositions();
                return;
            }

            var newDateTime = new DateTime(newDate.Year, newDate.Month, newDate.Day, hour, minute, 0);

            using var con = new SQLiteConnection(ConnStr);
            con.Open();

            // conflicto
            using (var cmd = con.CreateCommand())
            {
                cmd.CommandText = "SELECT COUNT(1) FROM Cita WHERE datetime(Fecha_Hora)=@fh AND Id<>@id AND (Estado IS NULL OR Estado<>'Cancelada')";
                cmd.Parameters.Add("@fh", DbType.String).Value = newDateTime.ToString("yyyy-MM-dd HH:mm");
                cmd.Parameters.Add("@id", DbType.String).Value = _dragTarget.Id;
                var c = (long)cmd.ExecuteScalar();
                if (c > 0)
                {
                    MessageBox.Show("Ya existe una cita en esa fecha y hora.");
                    ReflowPositions();
                    return;
                }
            }

            using (var cmd = con.CreateCommand())
            {
                cmd.CommandText = "UPDATE Cita SET Fecha_Hora=@fh WHERE Id=@id";
                cmd.Parameters.Add("@fh", DbType.String).Value = newDateTime.ToString("yyyy-MM-dd HH:mm");
                cmd.Parameters.Add("@id", DbType.String).Value = _dragTarget.Id;
                cmd.ExecuteNonQuery();
            }

            // Actualizar fuentes
            var src = _appointmentsWeekSource.FirstOrDefault(a => a.Id == _dragTarget.Id);
            if (src != null) src.FechaHora = newDateTime;
            var view = _viewSource.FirstOrDefault(a => a.Id == _dragTarget.Id);
            if (view != null) view.FechaHora = newDateTime;

            ReflowPositions();
            UpdateTodayCounter();
        }

        // ================== VMs ==================
        public class DayHeaderVM
        {
            public DateTime Date { get; set; }
            public string NombreCorto { get; set; }
            public string DiaNumero { get; set; }
            public string NombreLargo { get; set; }
        }

        public class OverlayRectVM : INotifyPropertyChanged
        {
            private double _left, _top, _width, _height;
            private Brush _fill;

            public double Left { get => _left; set { _left = value; OnPropertyChanged(nameof(Left)); } }
            public double Top { get => _top; set { _top = value; OnPropertyChanged(nameof(Top)); } }
            public double Width { get => _width; set { _width = value; OnPropertyChanged(nameof(Width)); } }
            public double Height { get => _height; set { _height = value; OnPropertyChanged(nameof(Height)); } }
            public Brush Fill { get => _fill; set { _fill = value; OnPropertyChanged(nameof(Fill)); } }

            public event PropertyChangedEventHandler PropertyChanged;
            private void OnPropertyChanged(string n) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
        }

        public class AppointmentCardVM : INotifyPropertyChanged
        {
            public AppointmentCardVM() { }
            public AppointmentCardVM(AppointmentCardVM other)
            {
                Id = other.Id; FechaHora = other.FechaHora; Nombre = other.Nombre; Servicio = other.Servicio;
                Telefono = other.Telefono; Observaciones = other.Observaciones; Color = other.Color; Tooltip = other.Tooltip;
            }

            public string Id { get; set; }
            public DateTime FechaHora { get; set; }
            public string Nombre { get; set; }
            public string Servicio { get; set; }
            public string Telefono { get; set; }
            public string Observaciones { get; set; }
            public Brush Color { get; set; }
            public string Hora => FechaHora.ToString("HH:mm");
            public string Tooltip { get; set; }

            private double _left, _top, _width, _height;
            public double Left { get => _left; set { _left = value; OnPropertyChanged(nameof(Left)); } }
            public double Top { get => _top; set { _top = value; OnPropertyChanged(nameof(Top)); } }
            public double Width { get => _width; set { _width = value; OnPropertyChanged(nameof(Width)); } }
            public double Height { get => _height; set { _height = value; OnPropertyChanged(nameof(Height)); } }

            public event PropertyChangedEventHandler PropertyChanged;
            private void OnPropertyChanged(string n) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
        }
    }
}
