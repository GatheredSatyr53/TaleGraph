using Microsoft.EntityFrameworkCore;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.Windows.Storage.Pickers;
using TaleGraph.Infrastructure;
using TaleGraph.Model.Entities;
using Windows.System;

namespace TaleGraph;

public sealed partial class MainWindow : Window
{
    private readonly RecentProjectsService recents = new();
    private readonly Stack<Edit> undo = new();
    private readonly Stack<Edit> redo = new();
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer saveTimer;
    private readonly HashSet<Action> pendingSaves = [];
    private string? projectPath;
    private int projectId;
    private int? sceneParent;
    private readonly List<int> openCharacterIds = [];
    private int? selectedCharacterId;
    private object? visibleSection;
    private bool restoringSelection;
    private bool pickingFile;

    public MainWindow()
    {
        InitializeComponent();
        saveTimer = DispatcherQueue.CreateTimer();
        saveTimer.Interval = TimeSpan.FromMilliseconds(500);
        saveTimer.IsRepeating = false;
        saveTimer.Tick += (_, _) => Run(Flush);
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Resources", "app.ico"));
        AppWindow.Closing += (_, args) => args.Cancel = !Run(Flush);
        AddShortcut(VirtualKey.Z, () => MoveEdit(undo, redo, edit => edit.Revert));
        AddShortcut(VirtualKey.Y, () => MoveEdit(redo, undo, edit => edit.Apply));
        Navigation.SelectedItem = Projects;
        Run(Render);
    }

    public void OpenOnStartup(string? path)
    {
        Run(() =>
        {
            var candidate = path ?? recents.Load().FirstOrDefault(File.Exists);
            if (candidate is not null)
                OpenProject(candidate);
        });
    }

    private void Navigate(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (saveTimer is null || restoringSelection)
            return;
        if (Run(() =>
        {
            Flush();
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
        UndoItem.IsEnabled = undo.Count > 0;
        RedoItem.IsEnabled = redo.Count > 0;
        Characters.IsEnabled = Scenes.IsEnabled = Relationships.IsEnabled = projectPath is not null;
        if (projectPath is null || Navigation.SelectedItem == Projects)
        {
            Heading.Text = "Проект";
            PageContent.Content = BuildProjects();
            return;
        }

        using var db = OpenDatabase();
        Heading.Text = Navigation.SelectedItem switch
        {
            var item when item == Characters => "Персонажи",
            var item when item == Scenes => "Сюжет",
            _ => "Отношения",
        };
        PageContent.Content = Navigation.SelectedItem switch
        {
            var item when item == Characters => BuildCharacters(db),
            var item when item == Scenes => BuildScenes(db),
            _ => BuildRelationships(db),
        };
    }

    private UIElement BuildProjects()
    {
        var open = new Button { Content = "Открыть файл…" };
        var create = new Button { Content = "Создать проект…" };
        open.Click += async (_, _) => await PickProject(false);
        create.Click += async (_, _) => await PickProject(true);
        var page = Column(Row(create, open));
        if (projectPath is not null)
            page.Children.Add(new TextBlock { Text = projectPath, TextWrapping = TextWrapping.Wrap });

        var paths = recents.Load();
        if (paths.Count > 0)
        {
            page.Children.Add(new TextBlock { Text = "Недавние" });
            foreach (var path in paths)
            {
                var openRecent = Button(Path.GetFileNameWithoutExtension(path), () => OpenProject(path));
                ToolTipService.SetToolTip(openRecent, path);
                page.Children.Add(Row(openRecent, Button("Убрать из списка", () =>
                {
                    recents.Remove(path);
                    Render();
                })));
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
                var picker = new FileSavePicker(AppWindow.Id) { SuggestedFileName = "Новый проект" };
                picker.FileTypeChoices.Add("Проект TaleGraph", new[] { ".tale" });
                var file = await picker.PickSaveFileAsync();
                if (file is not null)
                    CreateProject(file.Path);
            }
            else
            {
                var picker = new FileOpenPicker(AppWindow.Id);
                picker.FileTypeFilter.Add(".tale");
                var file = await picker.PickSingleFileAsync();
                if (file is not null)
                    OpenProject(file.Path);
            }
        }
        catch (Exception error)
        {
            ShowError(error);
        }
        finally
        {
            pickingFile = false;
        }
    }

    private void CreateProject(string path)
    {
        Flush();
        path = Path.GetFullPath(path);
        if (File.Exists(path))
            throw new IOException("Этот файл уже существует. Выберите новое имя проекта.");

        var temporaryPath = Path.Combine(Path.GetDirectoryName(path)!, $".{Guid.NewGuid():N}.tmp");
        File.Open(temporaryPath, FileMode.CreateNew).Dispose();

        try
        {
            using (var db = TaleGraphDbContext.Open(temporaryPath, pooling: false))
            {
                db.Database.Migrate();
                db.Projects.Add(new Project { Name = Path.GetFileNameWithoutExtension(path) });
                db.SaveChanges();
            }
            File.Move(temporaryPath, path);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
        OpenProject(path);
    }

    private void OpenProject(string path)
    {
        Flush();
        path = Path.GetFullPath(path);
        if (!File.Exists(path))
            throw new FileNotFoundException("Файл проекта не найден.", path);
        if (string.Equals(projectPath, path, StringComparison.OrdinalIgnoreCase))
            return;

        using var db = TaleGraphDbContext.Open(path);
        if (!db.Database.GetAppliedMigrations().Contains(db.Database.GetMigrations().First()))
            throw new InvalidDataException("Выбранный файл не содержит проект TaleGraph.");

        db.Database.Migrate();
        var project = db.Projects.OrderBy(item => item.Id).FirstOrDefault();
        if (project is null)
        {
            project = new Project { Name = Path.GetFileNameWithoutExtension(path) };
            db.Projects.Add(project);
            db.SaveChanges();
        }

        recents.Touch(path);
        projectPath = path;
        projectId = project.Id;
        sceneParent = null;
        selectedCharacterId = null;
        openCharacterIds.Clear();
        undo.Clear();
        redo.Clear();
        Title = $"{project.Name} — TaleGraph";
        Render();
    }

    private TaleGraphDbContext OpenDatabase() => TaleGraphDbContext.Open(projectPath!);

    private bool Run(Action action)
    {
        try
        {
            action();
            ErrorBar.IsOpen = false;
            return true;
        }
        catch (Exception error)
        {
            ShowError(error);
            return false;
        }
    }

    private void ShowError(Exception error)
    {
        ErrorBar.Message = error.GetBaseException().Message;
        ErrorBar.IsOpen = true;
    }

    private void ScheduleSave(Action save)
    {
        pendingSaves.Add(save);
        saveTimer.Stop();
        saveTimer.Start();
    }

    private void Flush()
    {
        saveTimer.Stop();
        foreach (var save in pendingSaves.ToArray())
        {
            save();
            pendingSaves.Remove(save);
        }
    }

    private void Save(Action<TaleGraphDbContext> change)
    {
        using var db = OpenDatabase();
        change(db);
        db.SaveChanges();
    }

    private record Edit(Action<TaleGraphDbContext> Apply, Action<TaleGraphDbContext> Revert);

    private void ApplyEdit(Action<TaleGraphDbContext> apply, Action<TaleGraphDbContext> revert, Action? afterSave = null)
    {
        Flush();
        Save(apply);
        undo.Push(new Edit(apply, revert));
        redo.Clear();
        afterSave?.Invoke();
        Render();
    }

    private void MoveEdit(Stack<Edit> from, Stack<Edit> to, Func<Edit, Action<TaleGraphDbContext>> operation)
    {
        if (!from.TryPeek(out var edit))
            return;
        Flush();
        Save(operation(edit));
        to.Push(from.Pop());
        Render();
    }

    private void InvokeNavigationItem(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        if (args.InvokedItemContainer == UndoItem)
            Run(() => MoveEdit(undo, redo, edit => edit.Revert));
        if (args.InvokedItemContainer == RedoItem)
            Run(() => MoveEdit(redo, undo, edit => edit.Apply));
    }

    private void AddShortcut(VirtualKey key, Action action)
    {
        var shortcut = new KeyboardAccelerator { Key = key, Modifiers = VirtualKeyModifiers.Control };
        shortcut.Invoked += (_, args) =>
        {
            if (FocusManager.GetFocusedElement(Root.XamlRoot) is TextBox)
                return;
            args.Handled = true;
            Run(action);
        };
        Root.KeyboardAccelerators.Add(shortcut);
    }

    private Button Button(string label, Action click)
    {
        var button = new Button { Content = label };
        button.Click += (_, _) => Run(click);
        return button;
    }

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

    private static TextBox Field(string label, string? text, bool multiline = false) =>
        new() { Header = label, Text = text ?? "", AcceptsReturn = multiline,
                TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap,
                MinHeight = multiline ? 80 : 0 };
}
