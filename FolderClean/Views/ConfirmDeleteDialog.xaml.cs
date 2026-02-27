using System.Windows;

namespace FolderClean.Views;

public partial class ConfirmDeleteDialog : Window
{
    public ConfirmDeleteDialog(int folderCount, string totalSize)
    {
        InitializeComponent();
        FolderCountText.Text = $"{folderCount:N0} folder{(folderCount == 1 ? "" : "s")}";
        TotalSizeText.Text = totalSize;
    }

    private void Yes_Click(object sender, RoutedEventArgs e) => DialogResult = true;
    private void No_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
