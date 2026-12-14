using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.Windows.Storage.Pickers;
using System.Windows.Input;
using TaleGraph.ViewModels;
using TaleGraph.Views;

namespace TaleGraph;

public sealed partial class MainWindow : Window
{
    private readonly MainViewModel viewModel = new();
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer saveTimer;

    private object? visibleSection;
    private bool restoringSelection;
    private bool pickingFile;

    public MainWindow()
    {
        InitializeComponent();
        Root.DataContext = viewModel;
        saveTimer = DispatcherQueue.CreateTimer();
        saveTimer.Interval = TimeSpan.FromMilliseconds(500);
        saveTimer.IsRepeating = false;
        saveTimer.Tick += (_, _) =>
        {
            if (viewModel.HasPendingSaves)
                viewModel.Run(viewModel.Flush);
        };
        viewModel.SaveRequested += Flush;
        viewModel.RefreshRequested += Render;
        viewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(MainViewModel.Title))
                Title = viewModel.Title;
            if (args.PropertyName == nameof(MainViewModel.Error))
            {
                ErrorBar.Message = viewModel.Error ?? "";
                ErrorBar.IsOpen = viewModel.Error is not null;
            }
        };
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Resources", "app.ico"));
        AppWindow.Closing += (_, args) => args.Cancel = !viewModel.Run(viewModel.Flush);
        Navigation.SelectedItem = Projects;
        viewModel.Run(Render);

        var greetingTimer = DispatcherQueue.CreateTimer();
        greetingTimer.Interval = TimeSpan.FromMinutes(1);
        greetingTimer.Tick += (_, _) =>
        {
            if (ProjectsPage.Visibility == Visibility.Visible)
                Heading.Text = MainViewModel.GetGreeting(DateTime.Now);
        };
        Closed += (_, _) => greetingTimer.Stop();
        greetingTimer.Start();
    }

    private void Flush()
    {
        if (viewModel.HasPendingSaves)
        {
            viewModel.Run(viewModel.Flush);
        }
    }

    public void OpenOnStartup(string? path) => viewModel.OpenOnStartup(path);

    private void Navigate(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (restoringSelection)
            return;
        if (viewModel.Run(() =>
        {
            viewModel.Flush();
            Render();
        }))
        {
            visibleSection = sender.SelectedItem;
            return;
        }

        restoringSelection = true;
        try
        {
            sender.SelectedItem = visibleSection;
        }
        finally
        {
            restoringSelection = false;
        }
    }

    private void Render()
    {
        UndoItem.IsEnabled = viewModel.UndoCommand.CanExecute(null);
        RedoItem.IsEnabled = viewModel.RedoCommand.CanExecute(null);
        Characters.IsEnabled = Scenes.IsEnabled = Relationships.IsEnabled = viewModel.ProjectPath is not null;
        var section = Navigation.SelectedItem;
        if (viewModel.ProjectPath is null || ReferenceEquals(section, Projects))
        {
            LoadProjects();
            ShowSection(ProjectsPage, Projects);
        }
        else if (ReferenceEquals(section, Characters))
        {
            LoadCharacters();
            ShowSection(CharactersPage, Characters);
        }
        else if (ReferenceEquals(section, Scenes))
        {
            LoadScenes();
            ShowSection(ScenesPage, Scenes);
        }
        else
        {
            LoadRelationships();
            ShowSection(RelationshipsPage, Relationships);
        }
    }

    private void ShowSection(FrameworkElement section, NavigationViewItem navigationItem)
    {
        if (!ReferenceEquals(section, ProjectsPage))
            ClearRecentCover();

        Heading.Text = ReferenceEquals(section, ProjectsPage)
            ? MainViewModel.GetGreeting(DateTime.Now)
            : (string)navigationItem.Content;
        foreach (var page in new FrameworkElement[] { ProjectsPage, CharactersPage, ScenesPage, RelationshipsPage })
            page.Visibility = ReferenceEquals(page, section) ? Visibility.Visible : Visibility.Collapsed;
        DefaultCover.Visibility = ProjectsPage.Visibility;
    }

    private async Task PickProject(bool create)
    {
        if (pickingFile)
            return;
        pickingFile = true;
        try
        {
            if (create)
            {
                var picker = new FolderPicker(AppWindow.Id);
                var folder = await picker.PickSingleFolderAsync();
                if (folder is not null)
                    await NameNewProject(folder.Path);
            }
            else
            {
                var picker = new FileOpenPicker(AppWindow.Id);
                picker.FileTypeFilter.Add(".tale");
                var file = await picker.PickSingleFileAsync();
                if (file is not null)
                    viewModel.Run(() => viewModel.OpenProject(file.Path));
            }
        }
        catch (Exception error)
        {
            viewModel.ReportError(error);
        }
        finally
        {
            pickingFile = false;
        }
    }

    private async Task NameNewProject(string folder)
    {
        var dialog = new NewProjectDialog { XamlRoot = Root.XamlRoot, ViewModel = viewModel, Folder = folder };
        await dialog.ShowAsync();
    }

    private async void InvokeNavigationItem(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        if (args.InvokedItemContainer == UndoItem)
            viewModel.UndoCommand.Execute(null);
        if (args.InvokedItemContainer == RedoItem)
            viewModel.RedoCommand.Execute(null);
        if (args.InvokedItemContainer == OpenItem)
            await PickProject(false);
        if (args.InvokedItemContainer == CreateItem)
            await PickProject(true);
        if (args.InvokedItemContainer == SaveItem)
            Flush();
    }

    private void UndoShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) =>
        InvokeShortcut(viewModel.UndoCommand, args);

    private void RedoShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) =>
        InvokeShortcut(viewModel.RedoCommand, args);

    private void InvokeShortcut(ICommand command, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (FocusManager.GetFocusedElement(Root.XamlRoot) is TextBox)
            return;
        args.Handled = true;
        if (command.CanExecute(null))
            command.Execute(null);
    }
}
