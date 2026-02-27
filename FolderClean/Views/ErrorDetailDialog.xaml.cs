using System.Collections.Generic;
using System.Windows;
using FolderClean.Models;

namespace FolderClean.Views;

public partial class ErrorDetailDialog : Window
{
    public ErrorDetailDialog(IReadOnlyList<DeleteResult> failedResults)
    {
        InitializeComponent();
        ErrorList.ItemsSource = failedResults;
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
