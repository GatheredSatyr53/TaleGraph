using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TaleGraph.ViewModels;

namespace TaleGraph.Views;

public sealed partial class NewProjectDialog : ContentDialog
{
    public NewProjectDialog() => InitializeComponent();

    internal MainViewModel ViewModel { get; set; } = null!;
    internal string Folder { get; set; } = "";

    private void CreateProject(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        args.Cancel = !ViewModel.Run(() => ViewModel.CreateProject(Folder, FileName.Text));
        Feedback.Text = ViewModel.Error ?? "";
        Feedback.Visibility = args.Cancel ? Visibility.Visible : Visibility.Collapsed;
    }
}
