using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TaleGraph.Model.Entities;
using TaleGraph.ViewModels;

namespace TaleGraph;

public sealed partial class MainWindow
{
    private UIElement BuildCharacters()
    {
        var characters = viewModel.LoadCharacters();
        var list = new ListView
        {
            ItemsSource = characters,
            DisplayMemberPath = nameof(CharacterEditorViewModel.Name),
            IsItemClickEnabled = true,
            SelectionMode = ListViewSelectionMode.None,
        };
        var tabs = new TabView { IsAddTabButtonVisible = false, CanReorderTabs = false };
        var page = new Grid { RowSpacing = 12, ColumnSpacing = 16 };
        page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        page.RowDefinitions.Add(new RowDefinition());
        page.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        page.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
        page.Children.Add(Button("Добавить персонажа", viewModel.AddCharacterCommand));
        Grid.SetRow(list, 1);
        page.Children.Add(list);
        Grid.SetRow(tabs, 1);
        Grid.SetColumn(tabs, 1);
        page.Children.Add(tabs);

        var byId = characters.ToDictionary(item => item.Id);
        foreach (var id in viewModel.OpenCharacterIds)
        {
            var character = byId[id];
            var tab = new TabViewItem { Tag = id, Content = CharacterEditor(character) };
            Bind(tab, TabViewItem.HeaderProperty, character, nameof(character.Name));
            tabs.TabItems.Add(tab);
        }
        var items = tabs.TabItems.OfType<TabViewItem>();
        tabs.SelectedItem = items.FirstOrDefault(tab => (int)tab.Tag == viewModel.SelectedCharacterId)
                            ?? items.FirstOrDefault();
        tabs.SelectionChanged += (_, _) =>
            viewModel.SelectedCharacterId = tabs.SelectedItem is TabViewItem { Tag: int id } ? id : null;
        tabs.TabCloseRequested += (_, args) =>
        {
            if (viewModel.CloseCharacter((int)args.Tab.Tag))
                tabs.TabItems.Remove(args.Tab);
        };
        list.ItemClick += (_, args) =>
        {
            if (args.ClickedItem is CharacterEditorViewModel character)
                viewModel.OpenCharacter(character.Id);
        };
        return page;
    }

    private static UIElement CharacterEditor(CharacterEditorViewModel character) => Scroll(Column(
        Field("Имя", character, nameof(character.Name)),
        Field("Прозвище", character, nameof(character.Nickname)),
        Field("Роль", character, nameof(character.Role)),
        Field("Внешность", character, nameof(character.Appearance), true),
        Field("Характер", character, nameof(character.Personality), true),
        Field("Предыстория", character, nameof(character.Background), true),
        Field("Цели", character, nameof(character.Goals), true),
        Field("Заметки", character, nameof(character.Notes), true),
        Button("Удалить персонажа", character.DeleteCommand)));

    private UIElement BuildScenes()
    {
        var (scenes, path) = viewModel.LoadScenes();
        var breadcrumb = new BreadcrumbBar
        {
            ItemsSource = new[] { "Сюжет" }.Concat(path.Select(item => item.Title)).ToList(),
        };
        breadcrumb.ItemClicked += (_, args) =>
            viewModel.NavigateToScene(args.Index == 0 ? null : path[args.Index - 1].Id);
        var page = Column(breadcrumb, Button("Добавить событие", viewModel.AddSceneCommand));

        foreach (var scene in scenes)
        {
            var status = new ComboBox { Header = "Статус", ItemsSource = Enum.GetValues<SceneStatus>() };
            Bind(status, ComboBox.SelectedItemProperty, scene, nameof(scene.Status), twoWay: true);
            var card = EditorCard(Column(
                Field("Название", scene, nameof(scene.Title)),
                status,
                Field("Краткое описание", scene, nameof(scene.Synopsis), true),
                Field("Текст", scene, nameof(scene.Content), true),
                Row(Button("Открыть последствия", scene.OpenChildrenCommand),
                    Button("Удалить событие", scene.DeleteCommand))));
            Bind(card, Expander.HeaderProperty, scene, nameof(scene.Title));
            page.Children.Add(card);
        }
        return Scroll(page);
    }

    private UIElement BuildRelationships()
    {
        var (characters, links) = viewModel.LoadRelationships();
        var page = Column(
            CharacterPicker("От кого", characters, nameof(viewModel.RelationshipFrom)),
            CharacterPicker("К кому", characters, nameof(viewModel.RelationshipTo)),
            Field("Тип связи", viewModel, nameof(viewModel.RelationshipKind)),
            Field("Описание", viewModel, nameof(viewModel.RelationshipDescription), true),
            Button("Добавить связь", viewModel.AddRelationshipCommand));
        foreach (var link in links)
        {
            var card = EditorCard(Column(
                Field("Тип связи", link, nameof(link.Kind)),
                Field("Описание", link, nameof(link.Description), true),
                Button("Удалить связь", link.DeleteCommand)));
            Bind(card, Expander.HeaderProperty, link, nameof(link.Label));
            page.Children.Add(card);
        }
        return Scroll(page);
    }

    private static Expander EditorCard(UIElement content) => new()
    {
        HorizontalAlignment = HorizontalAlignment.Stretch,
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
        Content = content,
    };

    private ComboBox CharacterPicker(string label, List<Character> characters, string property)
    {
        var picker = new ComboBox { Header = label, ItemsSource = characters, DisplayMemberPath = nameof(Character.Name) };
        Bind(picker, ComboBox.SelectedItemProperty, viewModel, property, twoWay: true);
        return picker;
    }
}
