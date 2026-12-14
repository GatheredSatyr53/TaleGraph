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
    private FrameworkElement? activeCoverLayer;
    private bool useFirstCoverLayer = true;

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

        hoveredRecentRow = row;
        var request = ++coverRequest;
        BitmapImage? image = null;
        try
        {
            var bytes = await Task.Run(() => ProjectCoverStorage.Read(item.Path));
            if (bytes is not null && IsHovered(request, row, item))
                image = await DecodeCover(bytes);
        }
        catch (Exception)
        {
            // Unreadable covers use the default ornament.
        }

        if (IsHovered(request, row, item))
            TransitionRecentCover(image);
    }

    private bool IsHovered(int request, FrameworkElement row, RecentProjectItem item) =>
        request == coverRequest && ReferenceEquals(hoveredRecentRow, row) && ReferenceEquals(row.DataContext, item) &&
        ProjectsPage.Visibility == Visibility.Visible;

    private async void HideRecentCover(object sender, PointerRoutedEventArgs args) =>
        await ScheduleDefaultCover(sender);

    private async void RecentRowUnloaded(object sender, RoutedEventArgs args) =>
        await ScheduleDefaultCover(sender);

    private async Task ScheduleDefaultCover(object sender)
    {
        if (!ReferenceEquals(sender, hoveredRecentRow))
            return;

        hoveredRecentRow = null;
        var request = ++coverRequest;
        // Give an adjacent row time to claim the hover before showing the ornament.
        await Task.Delay(150);
        if (request == coverRequest && ProjectsPage.Visibility == Visibility.Visible)
            TransitionRecentCover(null);
    }

    private void TransitionRecentCover(BitmapImage? image)
    {
        if (activeCoverLayer is not null)
            activeCoverLayer.Opacity = 0;

        if (image is null)
        {
            activeCoverLayer = null;
            DefaultCover.Opacity = 0.13;
            return;
        }

        DefaultCover.Opacity = 0;
        var (layer, brush) = useFirstCoverLayer
            ? (FirstCoverLayer, FirstCoverBrush)
            : (SecondCoverLayer, SecondCoverBrush);
        brush.ImageSource = image;
        layer.Opacity = 0.28;
        activeCoverLayer = layer;
        useFirstCoverLayer = !useFirstCoverLayer;
    }

    private void ClearRecentCover()
    {
        coverRequest++;
        hoveredRecentRow = null;
        TransitionRecentCover(null);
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
