using Npgsql.Internal;
using System;
using Microsoft.Win32; // Para SaveFileDialog
using System.Data;
using System.Data.SQLite;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Xml.Linq;
using static System.Net.Mime.MediaTypeNames;
using iTextSharp.text;
using iTextSharp.text.pdf;
using System.IO;
using PdfSharp.Pdf;
using PdfSharp.Drawing;
using MigraDoc.DocumentObjectModel;
using MigraDoc.Rendering;
using System.Reflection.Metadata;
using System.Windows.Media;


namespace Optica
{
    public partial class FacturaWindow : Window
    {
        private readonly string connectionString = "Data Source=optica.db;Version=3;";
        private int? facturaId = null;

        // Solo accesorios facturados
        private DataTable accesoriosFacturaTable;

        public FacturaWindow()
        {
            InitializeComponent();

            // Fecha visual (lblFecha es TextBlock)
            lblFecha.Text = DateTime.Now.ToString("dd/MM/yyyy", CultureInfo.CurrentCulture);

            // Preparar DataTable para accesorios facturados
            PrepararTablasAccesorios();

            // Eventos de recálculo
            accesoriosFacturaTable.RowChanged += (_, __) => RecalcularSaldoInterno();
            accesoriosFacturaTable.ColumnChanged += (_, __) => RecalcularSaldoInterno();
            dgAccesoriosFactura.CellEditEnding += DgAccesoriosFactura_CellEditEnding;
            dgAccesoriosFactura.CurrentCellChanged += (_, __) => RecalcularSaldoInterno();

            GenerarNuevaFactura();
        }

        #region Inicialización y Helpers

        private void PrepararTablasAccesorios()
        {
            accesoriosFacturaTable = new DataTable();
            accesoriosFacturaTable.Columns.Add("Code", typeof(string));
            accesoriosFacturaTable.Columns.Add("Name", typeof(string));
            accesoriosFacturaTable.Columns.Add("UnitPrice", typeof(decimal));
            accesoriosFacturaTable.Columns.Add("Quantity", typeof(int));
            accesoriosFacturaTable.Columns.Add("Total", typeof(decimal), "UnitPrice * Quantity");

            dgAccesoriosFactura.ItemsSource = accesoriosFacturaTable.DefaultView;
        }

        private void GenerarNuevaFactura()
        {
            try
            {
                using (var con = new SQLiteConnection(connectionString))
                {
                    con.Open();
                    using var cmd = new SQLiteCommand("SELECT IFNULL(MAX(IdFactura),0)+1 FROM Factura;", con);
                    int nuevoId = Convert.ToInt32(cmd.ExecuteScalar());

                    // lblIdFactura es TextBlock
                    lblIdFactura.Text = $"FAC-{nuevoId:D4}";
                    facturaId = null;

                    // Limpiar totales/entradas
                    txtPrecioLente.Text = "";
                    txtRefMontura.Text = "";
                    txtDescMontura.Text = "";
                    txtPrecioMontura.Text = "";
                    txtDescuento.Text = "";
                    txtAbonoEfectivo.Text = "";
                    txtAbonoTransferencia.Text = "";
                    txtTotal.Text = "";
                    txtSaldoPendiente.Text = "";
                    txtRefAccesorio.Text = "";
                    txtCantidadAccesorio.Text = "1";
                    txtTotalAccesorios.Text = "0,00";

                    accesoriosFacturaTable.Clear();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error generando nueva factura: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static decimal ParseDecimal(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return 0m;
            if (decimal.TryParse(value, NumberStyles.Any, CultureInfo.CurrentCulture, out var d)) return d;
            if (decimal.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out d)) return d;
            return 0m;
        }

        private decimal SumarTotalAccesorios()
        {
            try
            {
                if (accesoriosFacturaTable?.Rows.Count > 0)
                {
                    object sum = accesoriosFacturaTable.Compute("SUM(Total)", string.Empty);
                    if (sum != DBNull.Value) return Convert.ToDecimal(sum);
                }
            }
            catch { }
            return 0m;
        }

        private void RecalcularSaldoInterno()
        {
            try
            {
                decimal precioLente = ParseDecimal(txtPrecioLente.Text);
                decimal precioMontura = ParseDecimal(txtPrecioMontura.Text);
                decimal totalAccesorios = SumarTotalAccesorios();

                txtTotalAccesorios.Text = totalAccesorios.ToString("N2", CultureInfo.CurrentCulture);

                decimal descuento = ParseDecimal(txtDescuento.Text);
                decimal abonoEfectivo = ParseDecimal(txtAbonoEfectivo.Text);
                decimal abonoTransferencia = ParseDecimal(txtAbonoTransferencia.Text);

                decimal totalBruto = precioLente + precioMontura + totalAccesorios;
                decimal totalConDescuento = Math.Max(0, totalBruto - descuento);
                decimal abonos = abonoEfectivo + abonoTransferencia;
                decimal saldo = Math.Max(0, totalConDescuento - abonos);

                txtTotal.Text = totalConDescuento.ToString("N2", CultureInfo.CurrentCulture);
                txtSaldoPendiente.Text = saldo.ToString("N2", CultureInfo.CurrentCulture);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error recalculando saldo: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        #endregion

        #region Cliente (Cédula)

        private void Cedula_LostFocus(object sender, RoutedEventArgs e) => BuscarCliente(txtCedula.Text);
        private void Cedula_KeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) BuscarCliente(txtCedula.Text); }
        private void BuscarCedula_Click(object sender, RoutedEventArgs e) => BuscarCliente(txtCedula.Text);

        private void BuscarCliente(string cedula)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(cedula)) return;

                using (var con = new SQLiteConnection(connectionString))
                {
                    con.Open();
                    var cmd = new SQLiteCommand("SELECT Nombre,Telefono,FechaNacimiento FROM Cliente WHERE Cedula=@Cedula;", con);
                    cmd.Parameters.AddWithValue("@Cedula", cedula);

                    using (var rdr = cmd.ExecuteReader())
                    {
                        if (rdr.Read())
                        {
                            txtNombre.Text = rdr["Nombre"].ToString();
                            txtTelefono.Text = rdr["Telefono"].ToString();
                            if (DateTime.TryParse(rdr["FechaNacimiento"].ToString(), out var fechaNac))
                                dpFechaNacimiento.SelectedDate = fechaNac;

                            lblClienteMsg.Content = "Cliente encontrado.";
                            lblClienteMsg.Foreground = Brushes.Green;
                        }
                        else
                        {
                            txtNombre.Text = "";
                            txtTelefono.Text = "";
                            dpFechaNacimiento.SelectedDate = null;
                            lblClienteMsg.Content = "Cliente no registrado.";
                            lblClienteMsg.Foreground = Brushes.Red;
                        }
                    }

                    // Historia clínica (última)
                    var cmdHist = new SQLiteCommand("SELECT * FROM HistoriaClinica WHERE Cedula = @Cedula ORDER BY FechaRegistro DESC LIMIT 1; ", con);
                    cmdHist.Parameters.AddWithValue("@Cedula", cedula);
                    using (var rdr = cmdHist.ExecuteReader())
                    {
                        if (rdr.Read())
                        {
                            txtODEsfera.Text = rdr["ODEsfera"].ToString();
                            txtODCilindro.Text = rdr["ODCilindro"].ToString();
                            txtODEje.Text = rdr["ODEje"].ToString();
                            txtODAdicion.Text = rdr["ODAdicion"].ToString();

                            txtOIEsfera.Text = rdr["OIEsfera"].ToString();
                            txtOICilindro.Text = rdr["OICilindro"].ToString();
                            txtOIEje.Text = rdr["OIEje"].ToString();
                            txtOIAdicion.Text = rdr["OIAdicion"].ToString();
                            txtObservaciones.Text = rdr["Observaciones"].ToString();
                        }
                        else
                        {
                            // Limpio si no hay historia
                            txtODEsfera.Text = "";
                            txtODCilindro.Text = "";
                            txtODEje.Text = "";
                            txtODAdicion.Text = "";
                            txtOIEsfera.Text = "";
                            txtOICilindro.Text = "";
                            txtOIEje.Text = "";
                            txtOIAdicion.Text = "";
                            txtObservaciones.Text = "";
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error buscando cliente: " + ex.Message,
                                "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        #endregion

        #region Eventos de texto / grid

        private void RecalcularSaldo(object sender, TextChangedEventArgs e) => RecalcularSaldoInterno();

        private void DgAccesoriosFactura_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
        {
            if (e.EditAction == DataGridEditAction.Commit)
                Dispatcher.BeginInvoke(new Action(RecalcularSaldoInterno));
        }

        #endregion

        #region Lentes Formulados: Validación de Montura

        private void RefMontura_LostFocus(object sender, RoutedEventArgs e) => ValidarMontura();
        private void RefMontura_KeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) ValidarMontura(); }
        private void RefMontura_Validar_Click(object sender, RoutedEventArgs e) => ValidarMontura();

        private void ValidarMontura()
        {
            try
            {
                string refMontura = txtRefMontura.Text?.Trim();
                if (string.IsNullOrWhiteSpace(refMontura)) return;

                using (var con = new SQLiteConnection(connectionString))
                {
                    con.Open();
                    var cmd = new SQLiteCommand("SELECT Name, UnitPrice FROM Inventario WHERE Code=@Code LIMIT 1;", con);
                    cmd.Parameters.AddWithValue("@Code", refMontura);

                    using var rdr = cmd.ExecuteReader();
                    if (rdr.Read())
                    {
                        txtDescMontura.Text = rdr["Name"]?.ToString() ?? "";
                        txtPrecioMontura.Text = Convert.ToDecimal(rdr["UnitPrice"]).ToString("N2", CultureInfo.CurrentCulture);
                        RecalcularSaldoInterno();
                    }
                    else
                    {
                        MessageBox.Show("Referencia de montura no encontrada en Inventario.", "Validación", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error validando montura: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        #endregion

        #region Accesorios Facturados (entrada rápida REF + Cantidad)

        private void AgregarAccesorioFactura_Click(object sender, RoutedEventArgs e) => AddAccessoryFromInputs();

        private void RefAccesorio_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                AddAccessoryFromInputs();
                e.Handled = true;
            }
        }

        private void CantidadAccesorio_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                AddAccessoryFromInputs();
                e.Handled = true;
            }
        }

        private void AddAccessoryFromInputs()
        {
            try
            {
                string refAcc = txtRefAccesorio.Text?.Trim();
                if (string.IsNullOrWhiteSpace(refAcc))
                {
                    MessageBox.Show("Ingrese una referencia válida.", "Validación", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                int cantidadSolicitada = 1;
                int.TryParse(txtCantidadAccesorio.Text, out cantidadSolicitada);
                if (cantidadSolicitada <= 0) cantidadSolicitada = 1;

                using (var con = new SQLiteConnection(connectionString))
                {
                    con.Open();
                    var cmd = new SQLiteCommand(
                        "SELECT Name, UnitPrice, Quantity FROM Inventario WHERE Code=@Code LIMIT 1;", con);
                    cmd.Parameters.AddWithValue("@Code", refAcc);

                    using var rdr = cmd.ExecuteReader();
                    if (!rdr.Read())
                    {
                        MessageBox.Show("Accesorio no encontrado en inventario.", "Validación", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    string nombre = rdr["Name"]?.ToString() ?? "";
                    decimal precioUnit = Convert.ToDecimal(rdr["UnitPrice"]);
                    int stockActual = Convert.ToInt32(rdr["Quantity"]);

                    // Verificar si ya está en la factura y calcular total ya agregado
                    int yaEnFactura = 0;
                    var existente = accesoriosFacturaTable.AsEnumerable()
                        .FirstOrDefault(r => r.Field<string>("Code") == refAcc);
                    if (existente != null) yaEnFactura = existente.Field<int>("Quantity");

                    int disponible = stockActual - yaEnFactura;
                    if (disponible <= 0)
                    {
                        MessageBox.Show($"Sin stock disponible para {refAcc}. Stock actual: {stockActual}.", "Inventario", MessageBoxButton.OK, MessageBoxImage.Information);
                        return;
                    }

                    int aAgregar = cantidadSolicitada;
                    if (aAgregar > disponible)
                    {
                        aAgregar = disponible;
                        MessageBox.Show($"Solo hay {disponible} en stock. Se agregaron {aAgregar}.", "Inventario", MessageBoxButton.OK, MessageBoxImage.Information);
                    }

                    if (existente != null)
                    {
                        existente["Quantity"] = yaEnFactura + aAgregar;
                    }
                    else
                    {
                        var newRow = accesoriosFacturaTable.NewRow();
                        newRow["Code"] = refAcc;
                        newRow["Name"] = nombre;
                        newRow["UnitPrice"] = precioUnit;
                        newRow["Quantity"] = aAgregar;
                        accesoriosFacturaTable.Rows.Add(newRow);
                    }

                    txtRefAccesorio.Clear();
                    txtCantidadAccesorio.Text = "1";
                    RecalcularSaldoInterno();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error agregando accesorio: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        #endregion

        #region Guardar Factura (con descuento de inventario)

        private void GuardarFactura_Click(object sender, RoutedEventArgs e)
        {
            if (accesoriosFacturaTable.Rows.Count == 0 &&
                string.IsNullOrWhiteSpace(txtPrecioLente.Text) &&
                string.IsNullOrWhiteSpace(txtPrecioMontura.Text))
            {
                MessageBox.Show("No hay ítems para facturar.", "Validación", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                using (var con = new SQLiteConnection(connectionString))
                {
                    con.Open();
                    using var tx = con.BeginTransaction();

                    // Valores de la factura
                    decimal precioLente = ParseDecimal(txtPrecioLente.Text);
                    decimal precioMontura = ParseDecimal(txtPrecioMontura.Text);
                    decimal totalAccesorios = SumarTotalAccesorios();
                    decimal descuento = ParseDecimal(txtDescuento.Text);
                    decimal abonoEfectivo = ParseDecimal(txtAbonoEfectivo.Text);

                    decimal totalBruto = precioLente + precioMontura + totalAccesorios;
                    decimal total = Math.Max(0, totalBruto - descuento);
                    decimal saldo = Math.Max(0, total - abonoEfectivo);

                    int idFacturaUsado;

                    // INSERT o UPDATE en Factura
                    if (facturaId == null)
                    {
                        string sqlFactura = @"INSERT INTO Factura (RefLente, PrecioLente, RefMontura, PrecioMontura) 
                          VALUES (@RefLente, @PrecioLente, @RefMontura, @PrecioMontura);";
                        using var cmd = new SQLiteCommand(sqlFactura, con, tx);
                        cmd.Parameters.AddWithValue("@RefLente", txtRefLente.Text);
                        cmd.Parameters.AddWithValue("@PrecioLente", precioLente);
                        cmd.Parameters.AddWithValue("@RefMontura", txtRefMontura.Text);
                        cmd.Parameters.AddWithValue("@PrecioMontura", precioMontura);
                        cmd.ExecuteNonQuery();

                        // Obtener el Id generado de la factura insertada
                        using var cmdLast = new SQLiteCommand("SELECT last_insert_rowid();", con, tx);
                        idFacturaUsado = Convert.ToInt32(cmdLast.ExecuteScalar());

                        // 🔹 Descontar 1 del inventario de la montura
                        int stockMontura = 0;
                        using (var cmdStock = new SQLiteCommand("SELECT Quantity FROM Inventario WHERE Code=@Code;", con, tx))
                        {
                            cmdStock.Parameters.AddWithValue("@Code", txtRefMontura.Text);
                            object res = cmdStock.ExecuteScalar();
                            stockMontura = res == null || res == DBNull.Value ? 0 : Convert.ToInt32(res);
                        }

                        if (stockMontura <= 0)
                        {
                            tx.Rollback();
                            MessageBox.Show($"No hay stock disponible para la montura {txtRefMontura.Text}.",
                                            "Inventario", MessageBoxButton.OK, MessageBoxImage.Warning);
                            return;
                        }

                        using (var cmdUpd = new SQLiteCommand(
                            "UPDATE Inventario SET Quantity = Quantity - 1, LastUpdated = @Now WHERE Code=@Code;", con, tx))
                        {
                            cmdUpd.Parameters.AddWithValue("@Now", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                            cmdUpd.Parameters.AddWithValue("@Code", txtRefMontura.Text);
                            cmdUpd.ExecuteNonQuery();
                        }
                    }

                    else
                    {
                        string sqlFactura = @"UPDATE Factura 
                                      SET RefLente=@RefLente, PrecioLente=@PrecioLente,
                                          RefMontura=@RefMontura, PrecioMontura=@PrecioMontura
                                      WHERE IdFactura=@IdFactura;";
                        using var cmd = new SQLiteCommand(sqlFactura, con, tx);
                        cmd.Parameters.AddWithValue("@RefLente", txtRefLente.Text);
                        cmd.Parameters.AddWithValue("@PrecioLente", precioLente);
                        cmd.Parameters.AddWithValue("@RefMontura", txtRefMontura.Text);
                        cmd.Parameters.AddWithValue("@PrecioMontura", precioMontura);
                        cmd.Parameters.AddWithValue("@IdFactura", facturaId.Value);
                        cmd.ExecuteNonQuery();

                        idFacturaUsado = facturaId.Value;

                        // Borrar accesorios previos para esta factura
                        using var cmdDelAcc = new SQLiteCommand("DELETE FROM FacturaAccesorio WHERE IdFactura=@Id;", con, tx);
                        cmdDelAcc.Parameters.AddWithValue("@Id", idFacturaUsado);
                        cmdDelAcc.ExecuteNonQuery();
                    }

                    // INSERT en FacturaDetalle
                    string sqlDetalle = @"INSERT OR REPLACE INTO FacturaDetalle 
                                  (IdFactura, Fecha, Cedula, AbonoEfectivo, Descuento, Total, SaldoPendiente, Estado)
                                  VALUES (@IdFactura, @Fecha, @Cedula, @AbonoEfectivo, @Descuento, @Total, @Saldo, 'Facturado');";
                    using var cmdDetalle = new SQLiteCommand(sqlDetalle, con, tx);
                    cmdDetalle.Parameters.AddWithValue("@IdFactura", idFacturaUsado);
                    cmdDetalle.Parameters.AddWithValue("@Fecha", DateTime.Now.ToString("yyyy-MM-dd"));
                    cmdDetalle.Parameters.AddWithValue("@Cedula", txtCedula.Text);
                    cmdDetalle.Parameters.AddWithValue("@AbonoEfectivo", abonoEfectivo);
                    cmdDetalle.Parameters.AddWithValue("@Descuento", descuento);
                    cmdDetalle.Parameters.AddWithValue("@Total", total);
                    cmdDetalle.Parameters.AddWithValue("@Saldo", saldo);
                    cmdDetalle.ExecuteNonQuery();

                    // INSERT en FacturaAccesorio
                    // 🔹 Insertar accesorios de la factura
                    foreach (DataRow r in accesoriosFacturaTable.Rows)
                    {
                        string code = r["Code"].ToString();
                        decimal totalLinea = Convert.ToDecimal(r["Total"]);

                        // Insertar en FacturaAccesorio
                        using var cmdAcc = new SQLiteCommand(
                            @"INSERT INTO FacturaAccesorio (IdFactura, CodigoAccesorio, Total)
                            VALUES (@IdFactura, @Codigo, @Total);", con, tx);

                        cmdAcc.Parameters.AddWithValue("@IdFactura", idFacturaUsado);
                        cmdAcc.Parameters.AddWithValue("@Codigo", code);
                        cmdAcc.Parameters.AddWithValue("@Total", totalLinea);
                        cmdAcc.ExecuteNonQuery();

                        // 🔹 (Opcional) Descontar inventario del accesorio
                        using var cmdUpd = new SQLiteCommand(
                            "UPDATE Inventario SET Quantity = Quantity - 1, LastUpdated=@Now WHERE Code=@Code;", con, tx);
                        cmdUpd.Parameters.AddWithValue("@Now", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                        cmdUpd.Parameters.AddWithValue("@Code", code);
                        cmdUpd.ExecuteNonQuery();
                    }


                    tx.Commit();
                    MessageBox.Show("Factura guardada correctamente.", "OK", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error guardando factura: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }


        private static void EnsureFacturaAccesorioTable(SQLiteConnection con, SQLiteTransaction tx)
        {
            string ddl = @"
                CREATE TABLE IF NOT EXISTS FacturaAccesorio (
                    IdFacturaAccesorio INTEGER PRIMARY KEY AUTOINCREMENT,
                    IdFactura INTEGER NOT NULL,
                    CodigoAccesorio TEXT NOT NULL,
                    NombreAccesorio TEXT NOT NULL,
                    UnitPrice REAL NOT NULL,
                    Quantity INTEGER NOT NULL,
                    Total REAL NOT NULL
                );";
            using var cmd = new SQLiteCommand(ddl, con, tx);
            cmd.ExecuteNonQuery();
        }

        private void ActualizarInventario(DataTable accesoriosFacturaTable)
        {
            try
            {
                using (var con = new SQLiteConnection(connectionString))
                {
                    con.Open();
                    using (var tx = con.BeginTransaction())
                    {
                        // Agrupar por código para evitar duplicados
                        var accesorios = accesoriosFacturaTable.AsEnumerable()
                                         .GroupBy(r => r.Field<string>("Code"))
                                         .Select(g => new
                                         {
                                             Code = g.Key,
                                             Cantidad = g.Sum(r => r.Field<int>("Quantity"))
                                         });

                        // Validar stock de todos los accesorios
                        foreach (var acc in accesorios)
                        {
                            int stockActual = 0;
                            using (var cmdStock = new SQLiteCommand("SELECT Quantity FROM Inventario WHERE Code=@Code;", con, tx))
                            {
                                cmdStock.Parameters.AddWithValue("@Code", acc.Code);
                                object res = cmdStock.ExecuteScalar();
                                stockActual = res == null || res == DBNull.Value ? 0 : Convert.ToInt32(res);
                            }

                            if (stockActual < acc.Cantidad)
                            {
                                tx.Rollback();
                                MessageBox.Show($"Stock insuficiente para {acc.Code}. Disponible: {stockActual}, requerido: {acc.Cantidad}", "Inventario", MessageBoxButton.OK, MessageBoxImage.Warning);
                                return;
                            }
                        }

                        // Actualizar inventario
                        foreach (var acc in accesorios)
                        {
                            using (var cmdUpd = new SQLiteCommand(
                                @"UPDATE Inventario 
                          SET Quantity = Quantity - @Qty, 
                              LastUpdated = @Now 
                          WHERE Code = @Code;", con, tx))
                            {
                                cmdUpd.Parameters.AddWithValue("@Qty", acc.Cantidad);
                                cmdUpd.Parameters.AddWithValue("@Now", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                                cmdUpd.Parameters.AddWithValue("@Code", acc.Code);
                                cmdUpd.ExecuteNonQuery();
                            }
                        }

                        tx.Commit();
                        MessageBox.Show("Inventario actualizado correctamente.", "OK", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error actualizando inventario: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ExportarPdf_Click(object sender, RoutedEventArgs e)
            {
                SaveFileDialog saveFileDialog = new SaveFileDialog();
                saveFileDialog.Filter = "Archivos PDF (*.pdf)|*.pdf";
                saveFileDialog.FileName = "Factura.pdf";

                if (saveFileDialog.ShowDialog() == true)
                {
                    try
                    {
                        GenerarFacturaPDF(saveFileDialog.FileName);
                        MessageBox.Show("Factura exportada con éxito.", "Información", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Error al exportar PDF: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }

        private void GenerarFacturaPDF(string rutaArchivo)
        {
            var documento = new MigraDoc.DocumentObjectModel.Document();
            documento.Info.Title = "Factura de Venta";
            documento.Info.Subject = "Factura generada desde la aplicación";
            documento.Info.Author = "OptiBlueVision";

            var seccion = documento.AddSection();

            // Logo
            var logo = seccion.Headers.Primary.AddImage("logo.png"); // asegúrate de tener el archivo logo.png
            logo.Width = "3cm";
            logo.LockAspectRatio = true;
            logo.Left = MigraDoc.DocumentObjectModel.Shapes.ShapePosition.Left;

            // Encabezado
            var p = seccion.AddParagraph("OptiBlueVision");
            p.Format.Font.Size = 14;
            p.Format.Font.Bold = true;
            p.Format.SpaceAfter = "0.5cm";
            p.Format.Alignment = MigraDoc.DocumentObjectModel.ParagraphAlignment.Center;

            p = seccion.AddParagraph("Cuida y protege tu visión");
            p.Format.Font.Size = 10;
            p.Format.SpaceAfter = "0.5cm";
            p.Format.Alignment = MigraDoc.DocumentObjectModel.ParagraphAlignment.Center;

            // Historia Clínica
            p = seccion.AddParagraph("Historia Clínica");
            p.Format.Font.Bold = true;
            p.Format.Font.Size = 12;
            p.Format.SpaceAfter = "0.3cm";

            var tablaHistoria = seccion.AddTable();
            tablaHistoria.Borders.Width = 0.75;
            tablaHistoria.AddColumn("2cm");
            tablaHistoria.AddColumn("3cm");
            tablaHistoria.AddColumn("3cm");
            tablaHistoria.AddColumn("3cm");
            tablaHistoria.AddColumn("3cm");

            var filaHeader = tablaHistoria.AddRow();
            filaHeader.Shading.Color = MigraDoc.DocumentObjectModel.Colors.LightGray;
            filaHeader.Cells[0].AddParagraph("OJO");
            filaHeader.Cells[1].AddParagraph("Esfera");
            filaHeader.Cells[2].AddParagraph("Cilindro");
            filaHeader.Cells[3].AddParagraph("Eje");
            filaHeader.Cells[4].AddParagraph("Adición");

            var filaOD = tablaHistoria.AddRow();
            filaOD.Cells[0].AddParagraph("OD");
            filaOD.Cells[1].AddParagraph(txtODEsfera.Text);
            filaOD.Cells[2].AddParagraph(txtODCilindro.Text);
            filaOD.Cells[3].AddParagraph(txtODEje.Text);
            filaOD.Cells[4].AddParagraph(txtODAdicion.Text);

            var filaOI = tablaHistoria.AddRow();
            filaOI.Cells[0].AddParagraph("OI");
            filaOI.Cells[1].AddParagraph(txtOIEsfera.Text);
            filaOI.Cells[2].AddParagraph(txtOICilindro.Text);
            filaOI.Cells[3].AddParagraph(txtOIEje.Text);
            filaOI.Cells[4].AddParagraph(txtOIAdicion.Text);

            // Observaciones
            p = seccion.AddParagraph("\nObservaciones:");
            p.Format.Font.Bold = true;
            p.Format.SpaceBefore = "0.5cm";
            p = seccion.AddParagraph(txtObservaciones.Text);

            // Totales
            p = seccion.AddParagraph("\nValores de la Factura");
            p.Format.Font.Bold = true;
            p.Format.SpaceBefore = "0.5cm";

            var tabla = seccion.AddTable();
            tabla.Borders.Width = 0.75;
            tabla.AddColumn("10cm");
            tabla.AddColumn("5cm");

            var filaSubtotal = tabla.AddRow();
            filaSubtotal.Cells[0].AddParagraph("Subtotal");
            filaSubtotal.Cells[1].AddParagraph(txtTotal.Text);

            var filaDesc = tabla.AddRow();
            filaDesc.Cells[0].AddParagraph("Descuento");
            filaDesc.Cells[1].AddParagraph(txtDescuento.Text);

            var filaAbono = tabla.AddRow();
            filaAbono.Cells[0].AddParagraph("Abono");
            filaAbono.Cells[1].AddParagraph(txtAbonoEfectivo.Text);

            var filaSaldo = tabla.AddRow();
            filaSaldo.Cells[0].AddParagraph("Saldo Pendiente");
            filaSaldo.Cells[1].AddParagraph(txtSaldoPendiente.Text);

            // Mensaje final
            p = seccion.AddParagraph("\nRECUERDE SU CONTROL VISUAL EN UN AÑO");
            p.Format.Alignment = MigraDoc.DocumentObjectModel.ParagraphAlignment.Center;
            p.Format.Font.Size = 10;
            p.Format.SpaceBefore = "1cm";

            p = seccion.AddParagraph("¡Gracias por tu compra!");
            p.Format.Alignment = MigraDoc.DocumentObjectModel.ParagraphAlignment.Center;
            p.Format.Font.Size = 12;
            p.Format.Font.Bold = true;

            // Renderizar
            var pdfRenderer = new PdfDocumentRenderer(true);
            pdfRenderer.Document = documento;
            pdfRenderer.RenderDocument();
            pdfRenderer.Save(rutaArchivo);
        }



        #endregion
    }
}
