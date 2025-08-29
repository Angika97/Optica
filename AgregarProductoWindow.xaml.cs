using Optica.Models;
using System;
using System.Windows;          // <-- Aquí está Window, MessageBox y RoutedEventArgs
using Optica.Models;


namespace Optica
{
    public partial class AgregarProductoWindow : Window
    {
        public Producto ProductoNuevo { get; set; } = new Producto();

        public AgregarProductoWindow()
        {
            InitializeComponent();

            // Opciones de ejemplo para categorías
            CmbCategory.ItemsSource = new List<string>
        {
            "Lentes de Sol",
            "Monturas",
            "Lentes de Contacto",
            "Accesorios"
        };
        }

        private void BtnGuardar_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                ProductoNuevo.Code = TxtCode.Text.Trim();
                ProductoNuevo.Name = TxtName.Text.Trim();
                ProductoNuevo.Category = CmbCategory.SelectedItem?.ToString() ?? "";
                ProductoNuevo.Brand = TxtBrand.Text.Trim();
                ProductoNuevo.Supplier = TxtSupplier.Text.Trim();

                if (!int.TryParse(TxtQuantity.Text.Trim(), out int cantidad))
                    throw new Exception("La cantidad debe ser numérica.");
                ProductoNuevo.Quantity = cantidad;

                if (!decimal.TryParse(TxtPrice.Text.Trim(), out decimal precio))
                    throw new Exception("El precio debe ser numérico.");
                ProductoNuevo.UnitPrice = precio;

                DialogResult = true; // <-- Importante, para que el padre sepa que se guardó
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error: " + ex.Message, "Validación", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void BtnCancelar_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }

}
