using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace WebAgentManagerApp
{
    public static class ClientDialog
    {
        public static void Open(Window owner, ClientItem existingClient, List<ClientItem> clients, Action onSaved, Action<string> showToast)
        {
            bool isNew = (existingClient == null);
            ClientItem item = isNew ? new ClientItem() : existingClient;

            Window dlg = new Window
            {
                Title = isNew ? "Crear Nuevo Cliente" : "Editar Cliente",
                Width = 460,
                SizeToContent = SizeToContent.Height,
                MaxHeight = SystemParameters.WorkArea.Height,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = owner,
                ResizeMode = ResizeMode.NoResize,
                Background = AppleTheme.WindowBackground,
                Foreground = AppleTheme.PrimaryText,
                UseLayoutRounding = true,
                FontFamily = AppleTheme.InterfaceFont
            };

            StackPanel form = new StackPanel();

            form.Children.Add(AppleTheme.CreateDialogHeading(isNew ? "Registrar Nuevo Cliente / Empresa" : "Actualizar Cliente", "building"));

            form.Children.Add(AppleTheme.CreateFieldLabel("Nombre del Cliente / Empresa (ej. Maprial, Totalpec):"));
            TextBox txtName = WpfControlHelper.CreateStyledTextBox("Ej. Maprial", item.Name ?? "");
            txtName.Margin = new Thickness(0, 0, 0, 10);
            form.Children.Add(txtName);

            form.Children.Add(AppleTheme.CreateFieldLabel("Descripción / Notas generales (opcional):"));
            TextBox txtDesc = WpfControlHelper.CreateStyledTextBox(null, item.Description ?? "");
            txtDesc.Margin = new Thickness(0, 0, 0, 16);
            form.Children.Add(txtDesc);

            StackPanel btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };

            Button btnCancel = WpfControlHelper.CreateSecondaryButton("Cancelar");
            btnCancel.Click += (s, e) => dlg.Close();
            btnRow.Children.Add(btnCancel);

            Button btnSave = WpfControlHelper.CreatePrimaryButton(isNew ? "Crear Cliente" : "Guardar Cambios", "check");
            btnSave.Margin = new Thickness(10, 0, 0, 0);
            btnSave.Click += (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(txtName.Text))
                {
                    MessageBox.Show("Debes ingresar un nombre para el cliente.", "Campo requerido", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                item.Name = txtName.Text.Trim();
                item.Description = txtDesc.Text.Trim();

                if (isNew) clients.Add(item);
                if (onSaved != null) onSaved();
                if (showToast != null) showToast(isNew ? "Cliente '" + item.Name + "' creado exitosamente." : "Cambios guardados en '" + item.Name + "'.");
                dlg.Close();
            };
            btnRow.Children.Add(btnSave);

            form.Children.Add(btnRow);
            dlg.Content = AppleTheme.CreateDialogContent(form);
            dlg.ShowDialog();
        }
    }
}
