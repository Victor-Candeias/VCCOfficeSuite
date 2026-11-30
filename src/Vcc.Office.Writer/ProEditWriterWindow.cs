using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using ProEdit.Documents;
using ProEdit.Word.Avalonia;

namespace Vcc.Office.Writer;

/// <summary>
/// A real ProEdit document surface, deliberately separate from the legacy plain-text
/// editor until native DOCX round-tripping is verified on all supported platforms.
/// </summary>
public sealed class ProEditWriterWindow : Window
{
    private readonly WordEditorControl _richEditor;

    public ProEditWriterWindow(WindowIcon? icon = null, Document? document = null, string? filePath = null)
    {
        Title = "VCC Writer — Editor rico (ProEdit)";
        Icon = icon ?? WriterBranding.CreateWindowIcon();
        Width = 1280;
        Height = 900;
        MinWidth = 800;
        MinHeight = 580;
        Background = new SolidColorBrush(Color.Parse("#EEF1F5"));

        // ProEdit's built-in ribbon uses theme keys from this own package.
        // Scope the include to this window; do not change Launcher-wide styles.
        WriterDiagnostics.Write("Loading ProEdit ribbon resources.");
        Styles.Add(new StyleInclude((Uri?)null)
        {
            Source = new Uri("avares://ProEdit.Ribbon.Avalonia/WordRibbonTheme.axaml")
        });

        WriterDiagnostics.Write("Constructing WordEditorControl.");
        _richEditor = new WordEditorControl(document, filePath)
        {
            Name = "VccWriterProEdit",
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Stretch
        };
        _richEditor.OwnerWindow = this;
        _richEditor.WindowFactory = nextDocument =>
            new ProEditWriterWindow(Icon, nextDocument);
        Content = _richEditor;
        WriterDiagnostics.Write("WordEditorControl constructed and assigned to window.");
        var skia = typeof(SkiaSharp.SKCanvas).Assembly;
        WriterDiagnostics.Write($"SkiaSharp={skia.FullName}; location={skia.Location}; context={System.Runtime.Loader.AssemblyLoadContext.GetLoadContext(skia)?.Name}");
        LayoutUpdated += LogFirstLayout;
    }

    private void LogFirstLayout(object? sender, EventArgs e)
    {
        if (_richEditor.Bounds.Width <= 0 || _richEditor.Bounds.Height <= 0) return;
        LayoutUpdated -= LogFirstLayout;
        WriterDiagnostics.Write($"First editor layout; bounds={_richEditor.Bounds}; visible={_richEditor.IsVisible}");
    }

    public void OpenDocx(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!Path.GetExtension(path).Equals(".docx", StringComparison.OrdinalIgnoreCase))
            throw new NotSupportedException("O motor ProEdit abre ficheiros DOCX nesta fase.");
        if (!File.Exists(path))
            throw new FileNotFoundException("Documento não encontrado.", path);
        _richEditor.SetInitialDocument(null, path);
    }
}
