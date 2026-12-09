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
    [ObservableProperty] private string name;
    [ObservableProperty] private string nickname;
    [ObservableProperty] private string role;
    [ObservableProperty] private string appearance;
    [ObservableProperty] private string personality;
    [ObservableProperty] private string background;
    [ObservableProperty] private string goals;
    [ObservableProperty] private string notes;

    public CharacterEditorViewModel(Character entity, MainViewModel owner) : base(owner)
    {
        this.entity = entity;
        name = entity.Name ?? "";
        nickname = entity.Nickname ?? "";
        role = entity.Role ?? "";
        appearance = entity.Appearance ?? "";
        personality = entity.Personality ?? "";
        background = entity.Background ?? "";
        goals = entity.Goals ?? "";
        notes = entity.Notes ?? "";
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
    private readonly Scene entity;
    public int Id => entity.Id;
    [ObservableProperty] private string title;
    [ObservableProperty] private string synopsis;
    [ObservableProperty] private string content;
    [ObservableProperty] private SceneStatus status;

    public SceneEditorViewModel(Scene entity, MainViewModel owner) : base(owner)
    {
        this.entity = entity;
        title = entity.Title ?? "";
        synopsis = entity.Synopsis ?? "";
        content = entity.Content ?? "";
        status = entity.Status;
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
    [ObservableProperty] private string kind;
    [ObservableProperty] private string description;

    public RelationshipEditorViewModel(Relationship entity, MainViewModel owner, string endpoints) : base(owner)
    {
        this.entity = entity;
        Endpoints = endpoints;
        kind = entity.Kind ?? "";
        description = entity.Description ?? "";
        Save = owner.CreateSave<Relationship>(entity.Id, stored =>
        {
            stored.Kind = Kind;
            stored.Description = Description;
        });
    }

    [RelayCommand]
    private void Delete() => Owner.Run(() => Owner.DeleteRelationship(entity));
}
