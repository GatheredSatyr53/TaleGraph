using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TaleGraph.Model.Entities;

namespace TaleGraph.ViewModels;

public abstract class EditorViewModel(MainViewModel owner) : ObservableObject
{
    protected MainViewModel Owner { get; } = owner;
    protected Action? Save { get; init; }

    protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs args)
    {
        base.OnPropertyChanged(args);
        if (Save is not null)
            Owner.ScheduleSave(Save);
    }
}

public sealed partial class CharacterEditorViewModel : EditorViewModel
{
    private readonly Character entity;
    public int Id => entity.Id;
    [ObservableProperty]
    public partial string Name { get; set; }
    [ObservableProperty]
    public partial string Nickname { get; set; }
    [ObservableProperty]
    public partial string Role { get; set; }
    [ObservableProperty]
    public partial string Appearance { get; set; }
    [ObservableProperty]
    public partial string Personality { get; set; }
    [ObservableProperty]
    public partial string Background { get; set; }
    [ObservableProperty]
    public partial string Goals { get; set; }
    [ObservableProperty]
    public partial string Notes { get; set; }

    public CharacterEditorViewModel(Character entity, MainViewModel owner) : base(owner)
    {
        this.entity = entity;
        Name = entity.Name ?? "";
        Nickname = entity.Nickname ?? "";
        Role = entity.Role ?? "";
        Appearance = entity.Appearance ?? "";
        Personality = entity.Personality ?? "";
        Background = entity.Background ?? "";
        Goals = entity.Goals ?? "";
        Notes = entity.Notes ?? "";
        Save = owner.CreateSave<Character>(entity.Id, stored =>
        {
            stored.Name = Name;
            stored.Nickname = Nickname;
            stored.Role = Role;
            stored.Appearance = Appearance;
            stored.Personality = Personality;
            stored.Background = Background;
            stored.Goals = Goals;
            stored.Notes = Notes;
        });
    }

    [RelayCommand]
    private void Delete() => Owner.Run(() => Owner.DeleteCharacter(entity));
}

public sealed partial class SceneEditorViewModel : EditorViewModel
{
    private static readonly SceneStatus[] statuses = Enum.GetValues<SceneStatus>();
    private readonly Scene entity;

    public IReadOnlyList<SceneStatus> StatusOptions => statuses;
    public int Id => entity.Id;
    [ObservableProperty]
    public partial string Title { get; set; }
    [ObservableProperty]
    public partial string Synopsis { get; set; }
    [ObservableProperty]
    public partial string Content { get; set; }
    [ObservableProperty]
    public partial SceneStatus Status { get; set; }

    public SceneEditorViewModel(Scene entity, MainViewModel owner) : base(owner)
    {
        this.entity = entity;
        Title = entity.Title ?? "";
        Synopsis = entity.Synopsis ?? "";
        Content = entity.Content ?? "";
        Status = entity.Status;
        Save = owner.CreateSave<Scene>(entity.Id, stored =>
        {
            stored.Title = Title;
            stored.Synopsis = Synopsis;
            stored.Content = Content;
            stored.Status = Status;
        });
    }

    [RelayCommand]
    private void OpenChildren() => Owner.NavigateToScene(Id);

    [RelayCommand]
    private void Delete() => Owner.Run(() => Owner.DeleteScene(entity));
}

public sealed partial class RelationshipEditorViewModel : EditorViewModel
{
    private readonly Relationship entity;
    public int Id => entity.Id;
    public string Endpoints { get; }
    public string Label => string.IsNullOrWhiteSpace(Kind) ? Endpoints : $"{Endpoints} · {Kind}";
    [NotifyPropertyChangedFor(nameof(Label))]
    [ObservableProperty]
    public partial string Kind { get; set; }
    [ObservableProperty]
    public partial string Description { get; set; }

    public RelationshipEditorViewModel(Relationship entity, MainViewModel owner, string endpoints) : base(owner)
    {
        this.entity = entity;
        Endpoints = endpoints;
        Kind = entity.Kind ?? "";
        Description = entity.Description ?? "";
        Save = owner.CreateSave<Relationship>(entity.Id, stored =>
        {
            stored.Kind = Kind;
            stored.Description = Description;
        });
    }

    [RelayCommand]
    private void Delete() => Owner.Run(() => Owner.DeleteRelationship(entity));
}
