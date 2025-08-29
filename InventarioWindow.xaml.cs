using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Windows;
using Optica.Models;

namespace Optica
{
    public partial class InventarioWindow : Window
    {
        private string connectionString = "Data Source=optica.db;Version=3;"; // <-- cambia a tu ruta real

        public InventarioWindow()
        {
            InitializeComponent();

            // Al abrir la ventana se carga el inventario
            CargarInventario();
        }

        private void CargarInventario()
        {
            // Lista para almacenar los productos del inventario
            var productos = new List<Producto>();

            using (var connection = new SQLiteConnection(connectionString))
            {
                connection.Open();

                string queryInventario = @"SELECT Code, Name, Category, Brand, Quantity, UnitPrice, Supplier, LastUpdated 
                                           FROM Inventario;";

                using (var command = new SQLiteCommand(queryInventario, connection))
                {
                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            var producto = new Producto
                            {
                                Code = reader["Code"].ToString(),
                                Name = reader["Name"].ToString(),
                                Category = reader["Category"].ToString(),
                                Brand = reader["Brand"].ToString(),
                                Quantity = Convert.ToInt32(reader["Quantity"]),
                                UnitPrice = Convert.ToDecimal(reader["UnitPrice"]),
                                Supplier = reader["Supplier"].ToString(),
                                LastUpdated = DateTime.Parse(reader["LastUpdated"].ToString())
                            };

                            productos.Add(producto);
                        }
                    }
                }
            }

            // Asignar la lista de productos al DataGrid
            InventoryGrid.ItemsSource = productos;
        }

        private void BtnAgregarProducto_Click(object sender, RoutedEventArgs e)
        {
            // Mostrar el formulario para agregar
            AgregarProductoWindow ventana = new AgregarProductoWindow();

            if (ventana.ShowDialog() == true)
            {
                // Guardar en BD
                using (var connection = new SQLiteConnection(connectionString))
                {
                    connection.Open();

                    string insertQuery = @"INSERT INTO Inventario 
                                   (Code, Name, Category, Brand, Quantity, UnitPrice, Supplier, LastUpdated)
                                   VALUES (@Code, @Name, @Category, @Brand, @Quantity, @UnitPrice, @Supplier, @LastUpdated)";

                    using (var command = new SQLiteCommand(insertQuery, connection))
                    {
                        command.Parameters.AddWithValue("@Code", ventana.ProductoNuevo.Code);
                        command.Parameters.AddWithValue("@Name", ventana.ProductoNuevo.Name);
                        command.Parameters.AddWithValue("@Category", ventana.ProductoNuevo.Category);
                        command.Parameters.AddWithValue("@Brand", ventana.ProductoNuevo.Brand);
                        command.Parameters.AddWithValue("@Quantity", ventana.ProductoNuevo.Quantity);
                        command.Parameters.AddWithValue("@UnitPrice", ventana.ProductoNuevo.UnitPrice);
                        command.Parameters.AddWithValue("@Supplier", ventana.ProductoNuevo.Supplier);
                        command.Parameters.AddWithValue("@LastUpdated", DateTime.Now.ToString("yyyy-MM-dd"));

                        command.ExecuteNonQuery();
                    }
                }

                // Refrescar DataGrid
                CargarInventario();
            }
        }

    }
}
