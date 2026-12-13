using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.Windows.Storage.Pickers;
using System.Windows.Input;
using TaleGraph.ViewModels;
using Windows.System;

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
        saveTimer = DispatcherQueue.CreateTimer();
        saveTimer.Interval = TimeSpan.FromMilliseconds(500);
        saveTimer.IsRepeating = false;
        saveTimer.Tick += (_, _) =>
        {
            if (viewModel.HasPendingSaves)
                viewModel.Run(viewModel.Flush);
        };
        viewModel.SaveRequested += () =>
        {
            saveTimer.Stop();
            saveTimer.Start();
        };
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
        AddShortcut(VirtualKey.Z, viewModel.UndoCommand);
        AddShortcut(VirtualKey.Y, viewModel.RedoCommand);
        Navigation.SelectedItem = Projects;
        viewModel.Run(Render);
    }

    public void OpenOnStartup(string? path) => viewModel.OpenOnStartup(path);

    private void Navigate(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (saveTimer is null || restoringSelection)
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
        (Heading.Text, PageContent.Content) = section switch
        {
            _ when viewModel.ProjectPath is null || ReferenceEquals(section, Projects) =>
                ("Проект", BuildProjects()),
            _ when ReferenceEquals(section, Characters) => ("Персонажи", BuildCharacters()),
            _ when ReferenceEquals(section, Scenes) => ("Сюжет", BuildScenes()),
            _ => ("Отношения", BuildRelationships()),
        };
    }

    private UIElement BuildProjects()
    {
        var open = new Button { Content = "Открыть файл…" };
        var create = new Button { Content = "Создать проект…" };
        open.Click += async (_, _) => await PickProject(false);
        create.Click += async (_, _) => await PickProject(true);
        var page = Column(Row(create, open));
        if (viewModel.ProjectPath is not null)
            page.Children.Add(new TextBlock { Text = viewModel.ProjectPath, TextWrapping = TextWrapping.Wrap });

        var paths = viewModel.RecentProjects;
        if (paths.Count > 0)
        {
            page.Children.Add(new TextBlock { Text = "Недавние" });
            foreach (var path in paths)
            {
                var openRecent = Button(Path.GetFileNameWithoutExtension(path), viewModel.OpenRecentCommand, path);
                ToolTipService.SetToolTip(openRecent, path);

                var removeRecent = new Button
                {
                    Content = new FontIcon { Glyph = "\uE711", FontSize = 12 },
                    Style = (Style)Application.Current.Resources["SubtleButtonStyle"],
                    Width = 32,
                    Height = 32,
                    Padding = new Thickness(0),
                    Command = viewModel.RemoveRecentCommand,
                    CommandParameter = path
                };
                ToolTipService.SetToolTip(removeRecent, "Убрать из списка");
                AutomationProperties.SetName(removeRecent, $"Убрать из списка {openRecent.Content}");
                page.Children.Add(Row(openRecent, removeRecent));
            }
        }
        return Scroll(page);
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
        var input = new TextBox { Header = "Имя файла", Text = "Новый проект", MaxLength = 250 };
        var feedback = new TextBlock { TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
        var dialog = new ContentDialog
        {
            XamlRoot = Root.XamlRoot,
            Title = "Создать проект",
            Content = Column(input, feedback),
            PrimaryButtonText = "Создать",
            CloseButtonText = "Отмена",
            DefaultButton = ContentDialogButton.Primary,
        };
        dialog.PrimaryButtonClick += (_, args) =>
        {
            args.Cancel = !viewModel.Run(() => viewModel.CreateProject(folder, input.Text));
            feedback.Text = viewModel.Error ?? "";
            feedback.Visibility = args.Cancel ? Visibility.Visible : Visibility.Collapsed;
        };
        await dialog.ShowAsync();
    }

    private void InvokeNavigationItem(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        if (args.InvokedItemContainer == UndoItem)
            viewModel.UndoCommand.Execute(null);
        if (args.InvokedItemContainer == RedoItem)
            viewModel.RedoCommand.Execute(null);
    }

    private void AddShortcut(VirtualKey key, ICommand command)
    {
        var shortcut = new KeyboardAccelerator { Key = key, Modifiers = VirtualKeyModifiers.Control };
        shortcut.Invoked += (_, args) =>
        {
            if (FocusManager.GetFocusedElement(Root.XamlRoot) is TextBox)
                return;
            args.Handled = true;
            if (command.CanExecute(null))
                command.Execute(null);
        };
        Root.KeyboardAccelerators.Add(shortcut);
    }

    private static Button Button(string label, ICommand command, object? parameter = null) =>
        new() { Content = label, Command = command, CommandParameter = parameter };

    private static StackPanel Column(params UIElement[] elements) =>
        Panel(Orientation.Vertical, elements);

    private static StackPanel Row(params UIElement[] elements) =>
        Panel(Orientation.Horizontal, elements);

    private static StackPanel Panel(Orientation orientation, UIElement[] elements)
    {
        var panel = new StackPanel { Orientation = orientation, Spacing = 8 };
        foreach (var element in elements)
            panel.Children.Add(element);
        return panel;
    }

    private static ScrollViewer Scroll(UIElement content) =>
        new() { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

    private static TextBox Field(string label, object source, string property, bool multiline = false)
    {
        var box = new TextBox { Header = label, AcceptsReturn = multiline,
            TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap,
            MinHeight = multiline ? 80 : 0 };
        Bind(box, TextBox.TextProperty, source, property, twoWay: true);
        return box;
    }

    private static void Bind(FrameworkElement element, DependencyProperty target, object source,
                             string property, bool twoWay = false) =>
        element.SetBinding(target, new Microsoft.UI.Xaml.Data.Binding
        {
            Source = source,
            Path = new PropertyPath(property),
            Mode = twoWay ? Microsoft.UI.Xaml.Data.BindingMode.TwoWay : Microsoft.UI.Xaml.Data.BindingMode.OneWay,
            UpdateSourceTrigger = twoWay ? Microsoft.UI.Xaml.Data.UpdateSourceTrigger.PropertyChanged :
                                           Microsoft.UI.Xaml.Data.UpdateSourceTrigger.Default,
        });
}
