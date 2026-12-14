using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using TaleGraph.Infrastructure;
using TaleGraph.Model.Entities;

namespace TaleGraph.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    private readonly RecentProjectsService recents = new();
    private readonly Stack<Edit> undo = new();
    private readonly Stack<Edit> redo = new();
    private readonly HashSet<Action> pendingSaves = [];
    private int projectId;
    private int? sceneParent;

    [ObservableProperty]
    public partial string? ProjectPath { get; set; }
    [ObservableProperty]
    public partial string Title { get; set; }
    [ObservableProperty]
    public partial string? Error { get; set; }
    [ObservableProperty]
    public partial int? SelectedCharacterId { get; set; }

    private readonly List<int> openCharacterIds = [];
    public IReadOnlyList<int> OpenCharacterIds => openCharacterIds;
    public bool HasProjectCover { get; private set; }
    public bool HasPendingSaves => pendingSaves.Count > 0;
    public IReadOnlyList<string> RecentProjects => recents.Load();
    public event Action? RefreshRequested;
    public event Action? SaveRequested;

    public MainViewModel()
    {
        Title = "TaleGraph";
        RelationshipKind = "";
        RelationshipDescription = "";
    }

    internal static string GetGreeting(DateTime localTime) => localTime.Hour switch
    {
        < 6 => "Доброй ночи",
        < 12 => "Доброе утро",
        < 18 => "Добрый день",
        < 23 => "Добрый вечер",
        _ => "Доброй ночи",
    };

    public void OpenOnStartup(string? path) => Run(() =>
    {
        var candidate = path ?? RecentProjects.FirstOrDefault(File.Exists);
        if (candidate is not null)
            OpenProject(candidate);
    });

    [RelayCommand]
    private void OpenRecent(string path) => Run(() => OpenProject(path));

    [RelayCommand]
    private void RemoveRecent(string path) => Run(() =>
    {
        recents.Remove(path);
        Refresh();
    });

    public void CreateProject(string folder, string fileName)
    {
        fileName = fileName.Trim();
        if (fileName.EndsWith(".tale", StringComparison.OrdinalIgnoreCase))
            fileName = fileName[..^5].TrimEnd();
        if (fileName.Length == 0 || fileName.EndsWith('.') ||
            fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new ArgumentException("Введите допустимое имя файла проекта.");

        Flush();
        var path = Path.GetFullPath(Path.Combine(folder, fileName + ".tale"));
        if (File.Exists(path))
            throw new IOException("Этот файл уже существует. Выберите новое имя проекта.");

        var temporaryPath = Path.Combine(Path.GetDirectoryName(path)!, $".{Guid.NewGuid():N}.tmp");
        File.Open(temporaryPath, FileMode.CreateNew).Dispose();

        var project = new Project { Name = fileName };
        try
        {
            using (var db = TaleGraphDbContext.Open(temporaryPath, pooling: false))
            {
                db.Database.Migrate();
                db.Projects.Add(project);
                db.SaveChanges();
            }
            File.Move(temporaryPath, path);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
        ActivateProject(path, project);
    }

    public void OpenProject(string path)
    {
        Flush();
        path = Path.GetFullPath(path);
        if (!File.Exists(path))
            throw new FileNotFoundException("Файл проекта не найден.", path);
        if (string.Equals(ProjectPath, path, StringComparison.OrdinalIgnoreCase))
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

        ActivateProject(path, project);
    }

    private void ActivateProject(string path, Project project)
    {
        recents.Touch(path);
        ProjectPath = path;
        projectId = project.Id;
        HasProjectCover = project.CoverImage is not null;
        sceneParent = null;
        SelectedCharacterId = null;
        openCharacterIds.Clear();
        RelationshipFrom = RelationshipTo = null;
        RelationshipKind = RelationshipDescription = "";
        undo.Clear();
        redo.Clear();
        Title = $"{project.Name} — TaleGraph";
        Refresh();
    }

    public void SetProjectCover(string path, byte[]? image)
    {
        if (!string.Equals(path, ProjectPath, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Открытый проект изменился. Выберите обложку ещё раз.");
        if (image is { Length: > ProjectCoverStorage.MaxBytes or 0 })
            throw new InvalidDataException("Выберите непустое изображение размером до 8 МБ.");

        using var db = OpenDatabase();
        var updated = db.Projects.Where(project => project.Id == projectId)
            .ExecuteUpdate(update => update.SetProperty(project => project.CoverImage, image));
        if (updated != 1)
            throw new InvalidOperationException("Проект больше не существует.");

        HasProjectCover = image is not null;
        Refresh();
    }

    private TaleGraphDbContext OpenDatabase() => TaleGraphDbContext.Open(ProjectPath!);

    public bool Run(Action action)
    {
        try
        {
            action();
            Error = null;
            return true;
        }
        catch (Exception error)
        {
            ReportError(error);
            return false;
        }
    }

    public void ReportError(Exception error) => Error = error.GetBaseException().Message;

    public void ScheduleSave(Action save)
    {
        pendingSaves.Add(save);
        SaveRequested?.Invoke();
    }

    public void Flush()
    {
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
        Refresh();
    }

    private void MoveEdit(Stack<Edit> from, Stack<Edit> to, Func<Edit, Action<TaleGraphDbContext>> operation)
    {
        if (!from.TryPeek(out var edit))
            return;
        Flush();
        Save(operation(edit));
        to.Push(from.Pop());
        Refresh();
    }

    private bool CanUndo() => undo.Count > 0;
    private bool CanRedo() => redo.Count > 0;

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo() => Run(() => MoveEdit(undo, redo, edit => edit.Revert));

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo() => Run(() => MoveEdit(redo, undo, edit => edit.Apply));

    private void Refresh()
    {
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();
        RefreshRequested?.Invoke();
    }

    public List<CharacterEditorViewModel> LoadCharacters()
    {
        using var db = OpenDatabase();
        var items = db.Characters.AsNoTracking().Where(item => item.ProjectId == projectId)
            .OrderBy(item => item.Name).ToList();
        var ids = items.Select(item => item.Id).ToHashSet();
        openCharacterIds.RemoveAll(id => !ids.Contains(id));
        return items.Select(item => new CharacterEditorViewModel(item, this)).ToList();
    }

    [RelayCommand]
    private void AddCharacter() => Run(() =>
    {
        var character = new Character { ProjectId = projectId, Name = "Новый персонаж" };
        ApplyEdit(db => db.Add(character), db => RemoveEntity(db, character, character.Id), () =>
        {
            openCharacterIds.Add(character.Id);
            SelectedCharacterId = character.Id;
        });
    });

    public void OpenCharacter(int id) => Run(() =>
    {
        Flush();
        if (!openCharacterIds.Contains(id))
            openCharacterIds.Add(id);
        SelectedCharacterId = id;
        Refresh();
    });

    public bool CloseCharacter(int id) => Run(() =>
    {
        Flush();
        openCharacterIds.Remove(id);
    });

    public void DeleteCharacter(Character character)
    {
        List<Relationship> links = [];
        ApplyEdit(db =>
        {
            links = db.Relationships.Where(link => link.FromCharacterId == character.Id ||
                                                   link.ToCharacterId == character.Id).ToList();
            db.RemoveRange(links);
            RemoveEntity(db, character, character.Id);
        }, db =>
        {
            db.Add(character);
            db.AddRange(links);
        });
    }

    public (List<SceneEditorViewModel> Scenes, List<Scene> Path) LoadScenes()
    {
        using var db = OpenDatabase();
        var all = db.Scenes.AsNoTracking().Where(item => item.ProjectId == projectId)
            .OrderBy(item => item.Order).ThenBy(item => item.Id).ToList();
        var byId = all.ToDictionary(item => item.Id);
        if (sceneParent is int selected && !byId.ContainsKey(selected))
            sceneParent = null;
        var path = new List<Scene>();
        var seen = new HashSet<int>();
        for (var id = sceneParent; id is int value && seen.Add(value) && byId.TryGetValue(value, out var item);
             id = item.ParentId)
            path.Add(item);
        path.Reverse();

        return (all.Where(item => item.ParentId == sceneParent)
            .Select(item => new SceneEditorViewModel(item, this)).ToList(), path);
    }

    public void NavigateToScene(int? id) => Run(() =>
    {
        Flush();
        sceneParent = id;
        Refresh();
    });

    [RelayCommand]
    private void AddScene() => Run(() =>
    {
        using var db = OpenDatabase();
        var order = db.Scenes.Where(item => item.ProjectId == projectId && item.ParentId == sceneParent)
            .Max(item => (int?)item.Order) ?? 0;
        AddEntity(new Scene { ProjectId = projectId, ParentId = sceneParent, Order = order + 1,
                              Title = "Новое событие" });
    });

    public void DeleteScene(Scene scene)
    {
        List<Scene> descendants = [];
        ApplyEdit(db =>
        {
            var children = db.Scenes.AsNoTracking().Where(item => item.ProjectId == projectId)
                .ToList().ToLookup(item => item.ParentId);
            var remaining = new Queue<Scene>(children[scene.Id]);
            var seen = new HashSet<int> { scene.Id };
            descendants.Clear();
            while (remaining.TryDequeue(out var child))
            {
                if (!seen.Add(child.Id))
                    continue;
                descendants.Add(child);
                foreach (var next in children[child.Id])
                    remaining.Enqueue(next);
            }
            RemoveEntity(db, scene, scene.Id);
        }, db =>
        {
            db.Add(scene);
            db.AddRange(descendants);
        });
    }

    [ObservableProperty]
    public partial Character? RelationshipFrom { get; set; }
    [ObservableProperty]
    public partial Character? RelationshipTo { get; set; }
    [ObservableProperty]
    public partial string RelationshipKind { get; set; }
    [ObservableProperty]
    public partial string RelationshipDescription { get; set; }

    public (List<Character> Characters, List<RelationshipEditorViewModel> Relationships) LoadRelationships()
    {
        using var db = OpenDatabase();
        var characters = db.Characters.AsNoTracking().Where(item => item.ProjectId == projectId)
            .OrderBy(item => item.Name).ToList();

        var names = characters.ToDictionary(item => item.Id, item => item.Name);
        var links = db.Relationships.AsNoTracking().Where(item => item.ProjectId == projectId)
            .OrderBy(item => item.Id).ToList();
        RelationshipFrom = characters.Find(item => item.Id == RelationshipFrom?.Id);
        RelationshipTo = characters.Find(item => item.Id == RelationshipTo?.Id);
        return (characters, links.Select(link => new RelationshipEditorViewModel(link, this,
            names.GetValueOrDefault(link.FromCharacterId, "#" + link.FromCharacterId) + " → " +
            names.GetValueOrDefault(link.ToCharacterId, "#" + link.ToCharacterId))).ToList());
    }

    [RelayCommand]
    private void AddRelationship() => Run(() =>
    {
        if (RelationshipFrom is not { } source || RelationshipTo is not { } target || source.Id == target.Id)
            throw new InvalidOperationException("Выберите двух разных персонажей.");

        using var db = OpenDatabase();
        if (db.Relationships.Any(link => link.ProjectId == projectId &&
            link.FromCharacterId == source.Id && link.ToCharacterId == target.Id))
            throw new InvalidOperationException("Связь в этом направлении уже есть.");

        AddEntity(new Relationship
        {
            ProjectId = projectId,
            FromCharacterId = source.Id,
            ToCharacterId = target.Id,
            Kind = RelationshipKind.Trim(),
            Description = RelationshipDescription,
        });
        RelationshipKind = RelationshipDescription = "";
    });

    public void DeleteRelationship(Relationship link) =>
        ApplyEdit(db => RemoveEntity(db, link, link.Id), db => db.Add(link));

    public Action CreateSave<TEntity>(int id, Action<TEntity> update) where TEntity : class =>
        () => Save(db => update(Require<TEntity>(db, id)));

    private void AddEntity<TEntity>(TEntity item) where TEntity : class =>
        ApplyEdit(db => db.Add(item), db => RemoveEntity(db, item, db.Entry(item).Property<int>("Id").CurrentValue));

    private static TEntity Require<TEntity>(TaleGraphDbContext db, int id) where TEntity : class =>
        db.Find<TEntity>(id) ?? throw new InvalidOperationException("Запись больше не существует.");

    private static void RemoveEntity<TEntity>(TaleGraphDbContext db, TEntity snapshot, int id) where TEntity : class
    {
        var stored = Require<TEntity>(db, id);
        var snapshotValues = db.Entry(snapshot).CurrentValues;
        snapshotValues.SetValues(stored);
        db.Remove(stored);
    }
}
