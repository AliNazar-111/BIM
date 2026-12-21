using System.Windows;

namespace BIMDesigner.UI;

/// <summary>The project's materials and their faces, and renderings of the 3D view.</summary>
public partial class MainWindow
{
    private MaterialsWindow? _materialsWindow;
    private RenderWindow? _renderWindow;

    private void OnMaterials(object sender, RoutedEventArgs e) => OpenMaterials();

    /// <summary>The Materials window: each material's colours and the pattern its face is laid in.</summary>
    internal MaterialsWindow OpenMaterials() => Open(ref _materialsWindow, () => new MaterialsWindow(this));

    private void OnRender(object sender, RoutedEventArgs e) => OpenRender();

    /// <summary>The Render window, for the 3D view as it looks - opened first if it is not.</summary>
    internal RenderWindow OpenRender()
    {
        if (ModelPanel.Visibility != Visibility.Visible || Model3D.Elevation is not null) Show3D();
        return Open(ref _renderWindow, () => new RenderWindow(this, Model3D));
    }
}
