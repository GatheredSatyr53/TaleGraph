using Microsoft.EntityFrameworkCore;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TaleGraph.Infrastructure;
using TaleGraph.Model.Entities;

namespace TaleGraph;

public sealed partial class MainWindow
{
    private UIElement BuildCharacters(TaleGraphDbContext db)
    {
        var characters = db.Characters.AsNoTracking().Where(item => item.ProjectId == projectId)
            .OrderBy(item => item.Name).ToList();
        var list = new ListView
        {
            IsItemClickEnabled = true,
            SelectionMode = ListViewSelectionMode.None,
        };
        var listItems = characters.ToDictionary(item => item.Id,
            item => new ListViewItem { Content = item.Name, Tag = item });
        foreach (var item in characters)
            list.Items.Add(listItems[item.Id]);
        var tabs = new TabView { IsAddTabButtonVisible = false, CanReorderTabs = false };
        tabs.HorizontalAlignment = HorizontalAlignment.Stretch;
        var page = new Grid { RowSpacing = 12, ColumnSpacing = 16 };
        page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        page.RowDefinitions.Add(new RowDefinition());
        page.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        page.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });

        var add = Button("Добавить персонажа", () =>
        {
            var character = new Character { ProjectId = projectId, Name = "Новый персонаж" };
            ApplyEdit(store => store.Add(character), store => RemoveEntity(store, character, character.Id), () =>
            {
                openCharacterIds.Add(character.Id);
                selectedCharacterId = character.Id;
            });
        });
        page.Children.Add(add);
        Grid.SetRow(list, 1);
        page.Children.Add(list);
        Grid.SetRow(tabs, 1);
        Grid.SetColumn(tabs, 1);
        page.Children.Add(tabs);

        var byId = characters.ToDictionary(item => item.Id);
        openCharacterIds.RemoveAll(id => !byId.ContainsKey(id));
        foreach (var id in openCharacterIds)
        {
            var character = byId[id];
            var tab = new TabViewItem { Header = character.Name, Tag = id };
            tab.Content = CharacterEditor(character, tab, listItems[id]);
            tabs.TabItems.Add(tab);
        }
        var selectedTab = tabs.TabItems.Cast<TabViewItem>()
            .FirstOrDefault(tab => (int)tab.Tag == selectedCharacterId);
        tabs.SelectedItem = selectedTab ?? tabs.TabItems.OfType<TabViewItem>().FirstOrDefault();
        tabs.SelectionChanged += (_, _) =>
            selectedCharacterId = tabs.SelectedItem is TabViewItem { Tag: int id } ? id : null;
        tabs.TabCloseRequested += (_, args) => Run(() =>
        {
            Flush();
            openCharacterIds.Remove((int)args.Tab.Tag);
            tabs.TabItems.Remove(args.Tab);
        });
        list.ItemClick += (_, args) => Run(() =>
        {
            if (args.ClickedItem is not ListViewItem { Tag: Character character })
                return;
            Flush();
            if (!openCharacterIds.Contains(character.Id))
                openCharacterIds.Add(character.Id);
            selectedCharacterId = character.Id;
            Render();
        });
        return page;
    }

    private UIElement CharacterEditor(Character character, TabViewItem tab, ListViewItem listItem)
    {
        var name = Field("Имя", character.Name);
        var nickname = Field("Прозвище", character.Nickname);
        var role = Field("Роль", character.Role);
        var appearance = Field("Внешность", character.Appearance, true);
        var personality = Field("Характер", character.Personality, true);
        var background = Field("Предыстория", character.Background, true);
        var goals = Field("Цели", character.Goals, true);
        var notes = Field("Заметки", character.Notes, true);

        void SaveCharacter() => Save(db =>
        {
            var stored = Require<Character>(db, character.Id);
            stored.Name = name.Text;
            stored.Nickname = nickname.Text;
            stored.Role = role.Text;
            stored.Appearance = appearance.Text;
            stored.Personality = personality.Text;
            stored.Background = background.Text;
            stored.Goals = goals.Text;
            stored.Notes = notes.Text;
        });

        Watch(SaveCharacter, name, nickname, role, appearance, personality, background, goals, notes);
        name.TextChanged += (_, _) =>
        {
            tab.Header = name.Text;
            listItem.Content = name.Text;
        };
        var remove = Button("Удалить персонажа", () =>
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
        });
        return Scroll(Column(name, nickname, role, appearance, personality, background, goals, notes, remove));
    }

    private UIElement BuildScenes(TaleGraphDbContext db)
    {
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

        void NavigateTo(int? id)
        {
            Flush();
            sceneParent = id;
            Render();
        }

        var breadcrumb = new BreadcrumbBar
        {
            ItemsSource = new[] { "Сюжет" }.Concat(path.Select(item => item.Title)).ToList(),
        };
        breadcrumb.ItemClicked += (_, args) =>
            Run(() => NavigateTo(args.Index == 0 ? null : path[args.Index - 1].Id));
        var level = all.Where(item => item.ParentId == sceneParent).ToList();
        var page = Column(breadcrumb, Button("Добавить событие", () =>
        {
            var order = level.Select(item => item.Order).DefaultIfEmpty().Max() + 1;
            AddEntity(new Scene { ProjectId = projectId, ParentId = sceneParent, Order = order,
                                  Title = "Новое событие" });
        }));

        foreach (var scene in level)
        {
            var title = Field("Название", scene.Title);
            var synopsis = Field("Краткое описание", scene.Synopsis, true);
            var content = Field("Текст", scene.Content, true);
            var status = new ComboBox
            {
                Header = "Статус",
                ItemsSource = Enum.GetValues<SceneStatus>(),
                SelectedItem = scene.Status,
            };

            void SaveScene() => Save(store =>
            {
                var stored = Require<Scene>(store, scene.Id);
                stored.Title = title.Text;
                stored.Synopsis = synopsis.Text;
                stored.Content = content.Text;
                if (status.SelectedItem is SceneStatus value)
                    stored.Status = value;
            });

            // Moving focus between expanded scene editors must preserve each scene's pending changes.
            Watch(SaveScene, title, synopsis, content);
            status.SelectionChanged += (_, _) => ScheduleSave(SaveScene);
            var details = Column(title, status, synopsis, content,
                Row(Button("Открыть последствия", () => NavigateTo(scene.Id)),
                    Button("Удалить событие", () => DeleteScene(scene))));
            var card = new Expander
            {
                Header = scene.Title,
                Content = details,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };
            title.TextChanged += (_, _) => card.Header = title.Text;
            page.Children.Add(card);
        }
        return Scroll(page);
    }

    private void DeleteScene(Scene scene)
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

    private UIElement BuildRelationships(TaleGraphDbContext db)
    {
        var characters = db.Characters.AsNoTracking().Where(item => item.ProjectId == projectId)
            .OrderBy(item => item.Name).ToList();
        var names = characters.ToDictionary(item => item.Id, item => item.Name);
        var links = db.Relationships.AsNoTracking().Where(item => item.ProjectId == projectId)
            .OrderBy(item => item.Id).ToList();
        var from = CharacterPicker("От кого", characters);
        var to = CharacterPicker("К кому", characters);
        var kind = Field("Тип связи", null);
        var description = Field("Описание", null, true);
        var page = Column(from, to, kind, description, Button("Добавить связь", () =>
        {
            if (from.SelectedItem is not Character source || to.SelectedItem is not Character target ||
                source.Id == target.Id)
                throw new InvalidOperationException("Выберите двух разных персонажей.");
            if (links.Any(link => link.FromCharacterId == source.Id && link.ToCharacterId == target.Id))
                throw new InvalidOperationException("Связь в этом направлении уже есть.");

            AddEntity(new Relationship { ProjectId = projectId, FromCharacterId = source.Id,
                ToCharacterId = target.Id, Kind = kind.Text.Trim(), Description = description.Text });
        }));

        foreach (var link in links)
        {
            var typeEdit = Field("Тип связи", link.Kind);
            var descriptionEdit = Field("Описание", link.Description, true);
            Watch(() => Save(store =>
            {
                var stored = Require<Relationship>(store, link.Id);
                stored.Kind = typeEdit.Text;
                stored.Description = descriptionEdit.Text;
            }), typeEdit, descriptionEdit);

            var endpoints = $"{names.GetValueOrDefault(link.FromCharacterId, "#" + link.FromCharacterId)} → " +
                            names.GetValueOrDefault(link.ToCharacterId, "#" + link.ToCharacterId);
            var card = new Expander
            {
                Header = RelationshipLabel(endpoints, link.Kind),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Content = Column(typeEdit, descriptionEdit, Button("Удалить связь", () =>
                    ApplyEdit(store => RemoveEntity(store, link, link.Id), store => store.Add(link)))),
            };
            typeEdit.TextChanged += (_, _) => card.Header = RelationshipLabel(endpoints, typeEdit.Text);
            page.Children.Add(card);
        }
        return Scroll(page);
    }

    private static string RelationshipLabel(string endpoints, string? kind) =>
        string.IsNullOrWhiteSpace(kind) ? endpoints : $"{endpoints} · {kind}";

    private static ComboBox CharacterPicker(string label, List<Character> characters) =>
        new() { Header = label, ItemsSource = characters, DisplayMemberPath = nameof(Character.Name) };

    private void Watch(Action save, params TextBox[] fields)
    {
        foreach (var field in fields)
            field.TextChanged += (_, _) => ScheduleSave(save);
    }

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
