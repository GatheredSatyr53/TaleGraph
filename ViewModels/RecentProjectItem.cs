using System.Windows.Input;

namespace TaleGraph.ViewModels;

public sealed record RecentProjectItem(string Path, string Name, ICommand OpenCommand, ICommand RemoveCommand);
