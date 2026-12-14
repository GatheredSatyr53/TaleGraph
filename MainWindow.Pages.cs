using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TaleGraph.Model.Entities;
using TaleGraph.ViewModels;

namespace TaleGraph;

public sealed partial class MainWindow
{
    private IReadOnlyList<Scene> scenePath = [];
    private bool loadingCharacterTabs;
    private bool loadingRelationshipPickers;

    private void LoadProjects()
    {
        ClearRecentCover();
        CoverActions.Visibility = viewModel.ProjectPath is null ? Visibility.Collapsed : Visibility.Visible;
        RemoveCoverButton.IsEnabled = viewModel.HasProjectCover;
        var recent = viewModel.RecentProjects.Select(path => new RecentProjectItem(
            path, Path.GetFileNameWithoutExtension(path), viewModel.OpenRecentCommand, viewModel.RemoveRecentCommand))
            .ToList();
        RecentList.ItemsSource = recent;
        RecentHeading.Visibility = recent.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OpenRecentProject(object sender, ItemClickEventArgs args)
    {
        if (args.ClickedItem is RecentProjectItem project && project.OpenCommand.CanExecute(project.Path))
            project.OpenCommand.Execute(project.Path);
    }

    private void LoadCharacters()
    {
        var characters = viewModel.LoadCharacters();
        var byId = characters.ToDictionary(item => item.Id);
        var tabs = new ObservableCollection<CharacterEditorViewModel>(
            viewModel.OpenCharacterIds.Select(id => byId[id]));
        loadingCharacterTabs = true;
        try
        {
            CharacterList.ItemsSource = characters;
            CharacterTabs.TabItemsSource = tabs;
            CharacterTabs.SelectedItem = tabs.FirstOrDefault(item => item.Id == viewModel.SelectedCharacterId)
                                         ?? tabs.FirstOrDefault();
        }
        finally
        {
            loadingCharacterTabs = false;
        }
    }

    private void OpenCharacter(object sender, ItemClickEventArgs args)
    {
        if (args.ClickedItem is CharacterEditorViewModel character)
            viewModel.OpenCharacter(character.Id);
    }

    private void SelectCharacterTab(object sender, SelectionChangedEventArgs args)
    {
        if (!loadingCharacterTabs)
            viewModel.SelectedCharacterId = (CharacterTabs.SelectedItem as CharacterEditorViewModel)?.Id;
    }

    private void CloseCharacterTab(TabView sender, TabViewTabCloseRequestedEventArgs args)
    {
        if (args.Item is CharacterEditorViewModel character &&
            sender.TabItemsSource is ObservableCollection<CharacterEditorViewModel> tabs &&
            viewModel.CloseCharacter(character.Id))
            tabs.Remove(character);
    }

    private void LoadScenes()
    {
        var (scenes, path) = viewModel.LoadScenes();
        scenePath = path;
        SceneBreadcrumb.ItemsSource = new[] { "Сюжет" }.Concat(path.Select(item => item.Title)).ToList();
        SceneList.ItemsSource = scenes;
    }

    private void NavigateToScene(BreadcrumbBar sender, BreadcrumbBarItemClickedEventArgs args) =>
        viewModel.NavigateToScene(args.Index == 0 ? null : scenePath[args.Index - 1].Id);

    private void LoadRelationships()
    {
        var (characters, links) = viewModel.LoadRelationships();
        loadingRelationshipPickers = true;
        try
        {
            RelationshipFromPicker.ItemsSource = characters;
            RelationshipToPicker.ItemsSource = characters;
            RelationshipFromPicker.SelectedItem = viewModel.RelationshipFrom;
            RelationshipToPicker.SelectedItem = viewModel.RelationshipTo;
            RelationshipList.ItemsSource = links;
        }
        finally
        {
            loadingRelationshipPickers = false;
        }
    }

    private void SelectRelationshipFrom(object sender, SelectionChangedEventArgs args)
    {
        if (!loadingRelationshipPickers)
            viewModel.RelationshipFrom = RelationshipFromPicker.SelectedItem as Character;
    }

    private void SelectRelationshipTo(object sender, SelectionChangedEventArgs args)
    {
        if (!loadingRelationshipPickers)
            viewModel.RelationshipTo = RelationshipToPicker.SelectedItem as Character;
    }
}
