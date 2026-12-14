using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.Windows.Storage.Pickers;
using TaleGraph.Infrastructure;
using TaleGraph.ViewModels;

namespace TaleGraph;

public sealed partial class MainWindow
{
    private FrameworkElement? hoveredRecentRow;
    private int coverRequest;

    private async void ChooseProjectCover(object sender, RoutedEventArgs args)
    {
        if (pickingFile || viewModel.ProjectPath is not { } projectPath)
            return;

        pickingFile = true;
        try
        {
            var picker = new FileOpenPicker(AppWindow.Id);
            foreach (var extension in new[] { ".jpg", ".jpeg", ".png" })
                picker.FileTypeFilter.Add(extension);

            var file = await picker.PickSingleFileAsync();
            if (file is null)
                return;

            await using var stream = File.OpenRead(file.Path);
            if (stream.Length is <= 0 or > ProjectCoverStorage.MaxBytes)
                throw new InvalidDataException("Выберите непустое изображение размером до 8 МБ.");

            var image = new byte[(int)stream.Length];
            await stream.ReadExactlyAsync(image);
            await DecodeCover(image);
            viewModel.Run(() => viewModel.SetProjectCover(projectPath, image));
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

    private void RemoveProjectCover(object sender, RoutedEventArgs args)
    {
        if (!pickingFile && viewModel.ProjectPath is { } path)
            viewModel.Run(() => viewModel.SetProjectCover(path, null));
    }

    private async void ShowRecentCover(object sender, PointerRoutedEventArgs args)
    {
        if (sender is not FrameworkElement { DataContext: RecentProjectItem item } row)
            return;

        ClearRecentCover();
        hoveredRecentRow = row;
        var request = coverRequest;
        try
        {
            var bytes = await Task.Run(() => ProjectCoverStorage.Read(item.Path));
            if (bytes is null || !IsHovered(request, row, item))
                return;

            var image = await DecodeCover(bytes);
            if (IsHovered(request, row, item))
            {
                RecentCover.ImageSource = image;
                DefaultCover.Visibility = Visibility.Collapsed;
            }
        }
        catch (Exception)
        {
            // An unreadable cover should leave the normal page background visible.
        }
    }

    private bool IsHovered(int request, FrameworkElement row, RecentProjectItem item) =>
        request == coverRequest && ReferenceEquals(hoveredRecentRow, row) && ReferenceEquals(row.DataContext, item) &&
        ProjectsPage.Visibility == Visibility.Visible;

    private void HideRecentCover(object sender, PointerRoutedEventArgs args) => ClearRecentCoverFor(sender);

    private void RecentRowUnloaded(object sender, RoutedEventArgs args) => ClearRecentCoverFor(sender);

    private void ClearRecentCoverFor(object sender)
    {
        if (ReferenceEquals(sender, hoveredRecentRow))
            ClearRecentCover();
    }

    private void ClearRecentCover()
    {
        coverRequest++;
        hoveredRecentRow = null;
        RecentCover.ImageSource = null;
        DefaultCover.Visibility = ProjectsPage.Visibility;
    }

    private static async Task<BitmapImage> DecodeCover(byte[] bytes)
    {
        using var memory = new MemoryStream(bytes, writable: false);
        using var stream = memory.AsRandomAccessStream();
        var image = new BitmapImage { DecodePixelWidth = 1920 };
        await image.SetSourceAsync(stream);
        return image;
    }
}
