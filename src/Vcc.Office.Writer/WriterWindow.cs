using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Vcc.Office.CoreShell;

namespace Vcc.Office.Writer;

/// <summary>Editor Writer com Ribbon e folha A4 visual; mantém os formatos de texto existentes.</summary>
public sealed class WriterWindow : Window
{
    private readonly VccWriterService _writer = new();
    private readonly TextBox _editor = new()
    {
        AcceptsReturn = true,
        AcceptsTab = true,
        TextWrapping = Avalonia.Media.TextWrapping.Wrap,
        FontSize = 16,
        MinHeight = 350,
        VerticalAlignment = VerticalAlignment.Stretch,
        HorizontalAlignment = HorizontalAlignment.Stretch
    };
    private readonly TextBlock _status = new() { Text = "Novo documento · ainda não guardado" };
    private readonly TextBlock _wordCount = new() { Text = "0 palavras" };
    private readonly Border _topRuler = new() { Name = "WriterTopRuler" };
    private readonly Border _bottomRuler = new() { Name = "WriterBottomRuler" };
    private readonly Border _verticalRuler = new() { Name = "WriterVerticalRuler" };
    private bool _showRulers = true;
    private const double PageWidth = 1024; // 794; // A4 at 96 DPI
    private const double PageHeight = 1123;
    private const double PageMargin = 38; //76; // approximately 2 cm

    private string _documentId = Guid.NewGuid().ToString("N");
    private string _documentTitle = "Sem título";
    private string? _currentPath;
    private bool _dirty;

    public WriterWindow(WindowIcon? icon = null)
    {
        Title = "VCC Writer — Sem título";
        Icon = icon ?? WriterBranding.CreateWindowIcon();
        Width = 1200;
        Height = 860;
        MinWidth = 700;
        MinHeight = 530;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Brush("#E9EDF2");

        var root = new DockPanel()
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };

        var ribbon = BuildRibbon();
        DockPanel.SetDock(ribbon, Dock.Top);
        root.Children.Add(ribbon);

        var footerContent = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto") };
        footerContent.Children.Add(_status);
        Grid.SetColumn(_wordCount, 1);
        footerContent.Children.Add(_wordCount);
        var pageLabel = new TextBlock
        {
            Text = "A4  ·  21 × 29,7 cm",
            Foreground = Brush("#4C596D"),
            Margin = new Thickness(22, 0, 0, 0)
        };
        Grid.SetColumn(pageLabel, 2);
        footerContent.Children.Add(pageLabel);
        var footer = new Border
        {
            Name = "WriterStatusBar",
            Background = Brushes.White,
            BorderBrush = Brush("#CDD5DF"),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(16, 9),
            Child = footerContent
        };
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);

        _editor.Name = "WriterEditor";
        _editor.MinHeight = PageHeight - 2 * PageMargin - 2;
        _editor.FontFamily = new FontFamily("Arial");
        _editor.FontSize = 16;
        _editor.Background = Brushes.White;
        _editor.Foreground = Brushes.Black;
        _editor.CaretBrush = Brushes.Black;
        _editor.SelectionBrush = Brush("#A9CEF8");
        _editor.BorderThickness = new Thickness(0);
        _editor.Padding = new Thickness(0);

        // FluentTheme paints PART_BorderElement directly in :pointerover and :focus.
        // A local value on that template part keeps the A4 paper white in every state.
        _editor.TemplateApplied += (_, args) =>
        {
            if (args.NameScope.Find<Border>("PART_BorderElement") is { } background)
            {
                background.Background = Brushes.White;
                background.BorderThickness = new Thickness(0);
            }
        };

        var page = new Border
        {
            Name = "WriterPage",
            Width = PageWidth,
            Height = PageHeight,
            Padding = new Thickness(PageMargin / 2),
            Background = Brushes.White,
            BorderBrush = Brush("#C9D0DB"),
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Child = _editor
        };

        BuildHorizontalRuler(_topRuler);
        BuildHorizontalRuler(_bottomRuler);
        BuildVerticalRuler();

        var topRow = new StackPanel 
        { 
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };

        topRow.Children.Add(new Border { Width = 32 });
        topRow.Children.Add(_topRuler);

        var pageRow = new StackPanel { Orientation = Orientation.Horizontal };
        pageRow.Children.Add(_verticalRuler);
        pageRow.Children.Add(page);

        var bottomRow = new StackPanel { Orientation = Orientation.Horizontal };
        bottomRow.Children.Add(new Border { Width = 32 });
        bottomRow.Children.Add(_bottomRuler);

        var workspace = new StackPanel
        {
            Name = "WriterPageWorkspace",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(20, 18, 20, 36)
        };

        workspace.Children.Add(topRow);
        workspace.Children.Add(pageRow);
        workspace.Children.Add(bottomRow);
        
        root.Children.Add(new ScrollViewer
        {
            Name = "WriterScrollViewer",
            Content = workspace,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        });

        Content = root;

        // Listen to the Text property directly: this fires synchronously for both
        // typed and programmatically loaded text, including in headless tests.
        _editor.PropertyChanged += (_, change) =>
        {
            if (change.Property != TextBox.TextProperty)
                return;
            _dirty = true;
            _wordCount.Text = CountWords(_editor.Text).ToString() + " palavras";
            UpdateTitle();
        };
    }

    private static IBrush Brush(string hex) => new SolidColorBrush(Color.Parse(hex));

    // The toolbar is owned by the Writer DLL, not the Launcher.
    // Rich-text controls will be enabled only when the editing engine supports round-trip formatting.
    private Control BuildRibbon()
    {
        var quickActions = new StackPanel
        {
            Name = "WriterQuickAccess",
            Orientation = Orientation.Horizontal,
            Spacing = 5,
            VerticalAlignment = VerticalAlignment.Center
        };
        quickActions.Children.Add(QuickCommand("＋", "Novo", () => _ = NewAsync(), "Criar um documento"));
        quickActions.Children.Add(QuickCommand("⌑", "Abrir", () => _ = OpenAsync(), "Abrir TXT ou DOCX"));
        quickActions.Children.Add(QuickCommand("▣", "Guardar", () => _ = SaveAsync(), "Guardar o documento"));

        var title = new TextBlock
        {
            Text = "VCC Writer",
            FontSize = 16,
            FontWeight = FontWeight.SemiBold,
            Foreground = Brush("#183154"),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(16, 0, 0, 0)
        };
        var quickRow = new DockPanel
        {
            Name = "WriterQuickRow",
            LastChildFill = true,
            Margin = new Thickness(15, 4, 15, 2),
            Height = 40
        };
        DockPanel.SetDock(quickActions, Dock.Right);
        quickRow.Children.Add(quickActions);
        quickRow.Children.Add(title);

        var file = new WrapPanel { Margin = new Thickness(12, 9), Orientation = Orientation.Horizontal };
        file.Children.Add(ToolGroup("DOCUMENTO",
            ToolCommand("＋", "Novo", () => _ = NewAsync(), "Criar documento"),
            ToolCommand("⌑", "Abrir", () => _ = OpenAsync(), "Importar TXT ou DOCX"),
            ToolCommand("▣", "Guardar", () => _ = SaveAsync(), "Guardar TXT"),
            ToolCommand("▤", "Guardar como", () => _ = SaveAsAsync(), "Guardar noutro ficheiro")));
        file.Children.Add(ToolGroup("EXPORTAR",
            ToolCommand("⇩", "Exportar DOCX", () => _ = ExportDocxAsync(),
                "Exportação DOCX de texto simples; não preserva formatação avançada")));

        var home = new WrapPanel { Margin = new Thickness(12, 9), Orientation = Orientation.Horizontal };
        home.Children.Add(ToolGroup("EDIÇÃO",
            ToolCommand("▣", "Selecionar tudo", () => { _editor.SelectAll(); _editor.Focus(); },
                "Selecionar todo o texto")));
        home.Children.Add(ToolGroup("MOTOR DE EDIÇÃO",
            ToolCommand("W", "Editor rico", OpenRichEditor,
                "Abrir o editor ProEdit com formatação e comandos DOCX próprios")));
        home.Children.Add(ToolGroup("TIPOGRAFIA",
            ToolCommand("A−", "Diminuir", () => ChangeTextSize(-1),
                "Reduzir tamanho de visualização"),
            ToolCommand("A+", "Aumentar", () => ChangeTextSize(1),
                "Aumentar tamanho de visualização")));
        var search = new TextBox
        {
            Name = "WriterFindText",
            PlaceholderText = "Localizar no documento",
            Width = 190,
            MinHeight = 32,
            CornerRadius = new CornerRadius(8),
            VerticalAlignment = VerticalAlignment.Center
        };
        home.Children.Add(ToolGroup("LOCALIZAR",
            search,
            ToolCommand("⌕", "Seguinte", () => FindNext(search.Text),
                "Localizar próxima ocorrência no documento")));
        home.Children.Add(new TextBlock
        {
            Text = "Edição de texto simples · estilos ricos em desenvolvimento",
            Foreground = Brush("#59687D"),
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 230,
            Margin = new Thickness(9, 7)
        });

        var view = new WrapPanel { Margin = new Thickness(12, 9), Orientation = Orientation.Horizontal };
        view.Children.Add(ToolGroup("PÁGINA",
            ToolCommand("▤", "Réguas", ToggleRulers, "Mostrar ou ocultar réguas"),
            ToolCommand("A−", "Zoom −", () => ChangeTextSize(-1), "Diminuir texto na pré-visualização"),
            ToolCommand("A+", "Zoom +", () => ChangeTextSize(1), "Aumentar texto na pré-visualização")));
        view.Children.Add(ToolGroup("FORMATO",
            new TextBlock
            {
                Text = "A4 · 21 × 29,7 cm",
                Foreground = Brush("#42536F"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 6)
            }));

        var tabs = new TabControl
        {
            Name = "WriterRibbonTabs",
            SelectedIndex = 1,
            Foreground = Brush("#243A58"),
            Items =
            {
                RibbonTab("Ficheiro", file),
                RibbonTab("Base", home),
                RibbonTab("Ver", view)
            }
        };

        var layout = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(quickRow, Dock.Top);
        layout.Children.Add(quickRow);
        layout.Children.Add(tabs);

        return new Border
        {
            Name = "WriterRibbon",
            Background = Brush("#F8FAFE"),
            BorderBrush = Brush("#D9E2EF"),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = layout
        };
    }

    private static TabItem RibbonTab(string title, Control content) => new()
    {
        Header = title,
        Content = content,
        Foreground = Brush("#243A58"),
        Background = Brush("#F8FAFE")
    };

    private static Button QuickCommand(string glyph, string label, Action callback, string tooltip)
    {
        var text = new TextBlock
        {
            Text = glyph + "  " + label,
            FontSize = 12,
            Foreground = Brush("#204F94"),
            VerticalAlignment = VerticalAlignment.Center
        };
        var button = new Button
        {
            Content = text,
            MinHeight = 30,
            Padding = new Thickness(10, 4),
            CornerRadius = new CornerRadius(7),
            BorderBrush = Brush("#DEE6F1"),
            BorderThickness = new Thickness(1),
            Background = Brushes.White
        };
        ToolTip.SetTip(button, tooltip);
        button.Click += (_, _) => callback();
        return button;
    }

    private static Border ToolGroup(string title, params Control[] controls)
    {
        var commands = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 5,
            VerticalAlignment = VerticalAlignment.Center
        };
        foreach (var control in controls) commands.Children.Add(control);
        var group = new StackPanel { Spacing = 6 };
        group.Children.Add(commands);
        group.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 10,
            FontWeight = FontWeight.SemiBold,
            TextAlignment = TextAlignment.Center,
            Foreground = Brush("#667994")
        });
        return new Border
        {
            Padding = new Thickness(9, 5),
            Margin = new Thickness(0, 0, 9, 0),
            BorderBrush = Brush("#DDE5EF"),
            BorderThickness = new Thickness(0, 0, 1, 0),
            Child = group
        };
    }

    private static Button ToolCommand(string glyph, string label, Action command, string description)
    {
        var icon = new TextBlock
        {
            Text = glyph,
            FontSize = 17,
            FontWeight = FontWeight.SemiBold,
            TextAlignment = TextAlignment.Center,
            Foreground = Brush("#2157A0")
        };
        var caption = new TextBlock
        {
            Text = label,
            FontSize = 11,
            Foreground = Brush("#273953"),
            HorizontalAlignment = HorizontalAlignment.Center
        };
        var content = new StackPanel { Spacing = 3, HorizontalAlignment = HorizontalAlignment.Center };
        content.Children.Add(icon);
        content.Children.Add(caption);
        var button = new Button
        {
            Content = content,
            MinWidth = 68,
            MinHeight = 61,
            Padding = new Thickness(9, 6),
            CornerRadius = new CornerRadius(9),
            BorderThickness = new Thickness(1),
            BorderBrush = Brush("#E0E7F2"),
            Background = Brushes.White,
            HorizontalContentAlignment = HorizontalAlignment.Center
        };
        ToolTip.SetTip(button, description);
        button.Click += (_, _) => command();
        return button;
    }

    private void OpenRichEditor()
    {
        try
        {
            ShowRichEditor();
            Status("Editor ProEdit aberto. A edição rica utiliza o seu próprio documento DOCX.");
        }
        catch (Exception ex)
        {
            ReportRichEditorError(ex);
        }
    }

    private void ReportRichEditorError(Exception ex)
    {
        var logged = WriterDiagnostics.Write("ERROR: ProEdit activation failed.", ex);
        Status("Não foi possível abrir o editor rico: " + ex.GetBaseException().Message);
        var dialog = new Window
        {
            Title = "VCC Writer — Erro no editor rico",
            Icon = Icon,
            Width = 640,
            Height = 310,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        var panel = new StackPanel { Margin = new Thickness(20), Spacing = 12 };
        panel.Children.Add(new TextBlock
        {
            Text = ex.GetBaseException().Message,
            TextWrapping = TextWrapping.Wrap
        });
        panel.Children.Add(new TextBox
        {
            Text = (logged ? "Diagnóstico: " : "Não foi possível gravar o diagnóstico em: ") + WriterDiagnostics.LogPath,
            IsReadOnly = true,
            TextWrapping = TextWrapping.Wrap
        });
        var close = new Button { Content = "Fechar" };
        close.Click += (_, _) => dialog.Close();
        panel.Children.Add(close);
        dialog.Content = new ScrollViewer { Content = panel };
        dialog.Show(this);
    }

    private void ShowRichEditor(string? path = null)
    {
        WriterDiagnostics.Write($"Activation requested (DOCX={path is not null}); OS={Environment.OSVersion}; architecture={System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture}; runtime={Environment.Version}; plugin={typeof(WriterWindow).Assembly.Location}");
        using var scope = System.Runtime.Loader.AssemblyLoadContext.EnterContextualReflection(typeof(WriterWindow).Assembly);
        WriterDiagnostics.Write("Constructing ProEditWriterWindow.");
        var rich = new ProEditWriterWindow(Icon, filePath: path)
        {
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        rich.Opened += (_, _) => WriterDiagnostics.Write($"Opened event; visible={rich.IsVisible}; bounds={rich.Bounds}");
        rich.Closed += (_, _) => WriterDiagnostics.Write("ProEdit window closed.");
        WriterDiagnostics.Write("Calling Window.Show.");
        rich.Show(this);
        rich.Activate();
        WriterDiagnostics.Write($"Window.Show completed; visible={rich.IsVisible}; active={rich.IsActive}; bounds={rich.Bounds}");
    }

    private void FindNext(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            Status("Escreva o texto a localizar.");
            return;
        }
        var text = _editor.Text ?? "";
        var start = Math.Clamp(_editor.SelectionEnd, 0, text.Length);
        var index = text.IndexOf(query, start, StringComparison.OrdinalIgnoreCase);
        if (index < 0 && start > 0)
            index = text.IndexOf(query, 0, StringComparison.OrdinalIgnoreCase);
        if (index < 0)
        {
            Status("Texto não encontrado: " + query);
            return;
        }
        _editor.SelectionStart = index;
        _editor.SelectionEnd = index + query.Length;
        _editor.Focus();
        Status("Ocorrência encontrada.");
    }

    private void ChangeTextSize(int delta)
    {
        // Visual preference only: the current TXT/DOCX engine does not persist run formatting.
        _editor.FontSize = Math.Clamp(_editor.FontSize + delta, 10, 28);
        Status("Tamanho de apresentação: " + _editor.FontSize + " px (não gravado no DOCX).");
    }

    private void ToggleRulers()
    {
        _showRulers = !_showRulers;
        _topRuler.IsVisible = _showRulers;
        _bottomRuler.IsVisible = _showRulers;
        _verticalRuler.IsVisible = _showRulers;
    }

    private static int CountWords(string? text) =>
        string.IsNullOrWhiteSpace(text) ? 0 :
        text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;

    private static void BuildHorizontalRuler(Border ruler)
    {
        var ticks = new StackPanel { Orientation = Orientation.Horizontal };
        for (var centimetre = 0; centimetre < 23; centimetre++)
        {
            ticks.Children.Add(new TextBlock
            {
                Text = centimetre.ToString(),
                Width = PageWidth / 23,
                FontSize = 10,
                Foreground = Brush("#566273"),
                TextAlignment = TextAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Stretch
            });
        }
        ruler.Width = PageWidth;
        ruler.Height = 26;
        ruler.Background = Brush("#F8FAFC");
        ruler.BorderBrush = Brush("#CFD7E1");
        ruler.BorderThickness = new Thickness(0, 0, 0, 1);
        ruler.Child = ticks;
    }

    private void BuildVerticalRuler()
    {
        var ticks = new StackPanel();
        for (var centimetre = 0; centimetre < 30; centimetre++)
        {
            ticks.Children.Add(new TextBlock
            {
                Text = centimetre.ToString(),
                Height = PageHeight / 30,
                FontSize = 10,
                Foreground = Brush("#566273"),
                TextAlignment = TextAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            });
        }
        _verticalRuler.Width = 28;
        _verticalRuler.Height = PageHeight;
        _verticalRuler.Background = Brush("#F8FAFC");
        _verticalRuler.BorderBrush = Brush("#CFD7E1");
        _verticalRuler.BorderThickness = new Thickness(0, 0, 1, 0);
        _verticalRuler.Child = ticks;
    }

    private static Button Action(string title, Action callback)
    {
        var button = new Button
        {
            Content = title,
            CornerRadius = new CornerRadius(9),
            Margin = new Thickness(0, 0, 8, 8),
            Padding = new Thickness(12, 8),
            Foreground = Brushes.Blue,
            Background = Brushes.White,
        };
        button.Click += (_, _) => callback();

        // Equivalente ao MouseEnter / MouseOver
        button.PointerEntered += (sender, e) =>
        {
            // Ação quando o rato passa por cima (ex: mudar cor ou cursor)
            button.Foreground = Brushes.White;
            button.Background = Brushes.Blue; // Exemplo: mudar a cor de fundo
        };

        // Equivalente ao MouseLeave
        button.PointerExited += (sender, e) =>
        {
            // Repor o estado normal quando o rato sai
            button.Foreground = Brushes.Blue;
            button.Background = Brushes.White; // Exemplo: mudar a cor de fundo
        };

        return button;
    }

    private void UpdateTitle() => Title = "VCC Writer — " + _documentTitle + (_dirty ? " *" : "");

    private void Status(string value) => _status.Text = value;

    private async Task ExecuteAsync(Func<Task> action)
    {
        try { await action(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or
            InvalidDataException or ArgumentException or InvalidOperationException)
        {
            Status("Erro: " + ex.Message);
        }
    }

    private async Task SyncDocumentAsync()
    {
        if (_writer.GetState(_documentId) != WriterDocumentState.Ready)
            await _writer.CreateAsync(_documentId, _documentTitle);
        await _writer.SetRichTextAsync(_documentId, _editor.Text ?? "");
    }

    /// <summary>Creates an editable document from a plugin-defined template; never overwrites a source.</summary>
    public Task ApplyTemplateAsync(string templateId)
    {
        var (title, content) = templateId switch
        {
            "letter" => ("Carta formal", "Destinatário: [Nome]\\nMorada: [Morada]\\n\\nAssunto: [Assunto]\\n\\nExmo.(a) Senhor(a),\\n\\n[Texto da carta]\\n\\nCom os melhores cumprimentos,\\n[Assinatura]"),
            "meeting" => ("Ata de reunião", "ATA DE REUNIÃO\\n\\nData: [Data]\\nLocal: [Local]\\nParticipantes: [Nomes]\\n\\n1. Ordem de trabalhos\\n2. Decisões\\n3. Ações e responsáveis\\n4. Próxima reunião"),
            "report" => ("Relatório simples", "RELATÓRIO\\n\\nTítulo: [Tema]\\nData: [Data]\\n\\n1. Resumo executivo\\n2. Contexto e objetivos\\n3. Desenvolvimento\\n4. Resultados\\n5. Conclusões e recomendações"),
            _ => throw new ArgumentException("Modelo desconhecido.", nameof(templateId))
        };
        _documentId = Guid.NewGuid().ToString("N");
        _documentTitle = title;
        _currentPath = null;
        _editor.Text = content.Replace("\\n", Environment.NewLine, StringComparison.Ordinal);
        _dirty = true;
        UpdateTitle();
        Status("Modelo aplicado — guarde o documento com um novo nome.");
        return Task.CompletedTask;
    }

    private async Task NewAsync() => await ExecuteAsync(async () =>
    {
        if (!await ConfirmDiscardAsync()) return;
        _documentId = Guid.NewGuid().ToString("N");
        _documentTitle = "Sem título";
        _currentPath = null;
        _editor.Text = "";
        _dirty = false;
        UpdateTitle();
        Status("Novo documento criado.");
    });

    private async Task<bool> ConfirmDiscardAsync()
    {
        if (!_dirty) return true;
        var confirm = new Window
        {
            Title = "Alterações por guardar",
            Icon = Icon,
            Width = 420,
            Height = 165,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        var layout = new StackPanel { Margin = new Thickness(18), Spacing = 12 };
        layout.Children.Add(new TextBlock { Text = "Descartar alterações por guardar?" });
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        var discard = new Button { Content = "Descartar" };
        var cancel = new Button { Content = "Cancelar" };
        discard.Click += (_, _) => confirm.Close(true);
        cancel.Click += (_, _) => confirm.Close(false);
        actions.Children.Add(discard);
        actions.Children.Add(cancel);
        layout.Children.Add(actions);
        confirm.Content = layout;
        return await confirm.ShowDialog<bool>(this);
    }

    private async Task OpenAsync() => await ExecuteAsync(async () =>
    {
        if (!await ConfirmDiscardAsync()) return;
        var items = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Abrir documento Writer", AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType("Documentos Writer") { Patterns = ["*.txt", "*.docx"] }]
        });
        if (items.Count == 0) return;
        var path = items[0].TryGetLocalPath() ??
            throw new InvalidOperationException("Apenas são suportados ficheiros locais.");
        await OpenDocumentAsync(path);
    });

    /// <summary>Called by the generic Launcher; DOCX remains a text-only import.</summary>
    public async Task OpenDocumentAsync(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!File.Exists(path)) throw new FileNotFoundException("Documento não encontrado.", path);
        var ext = Path.GetExtension(path);
        if (!ext.Equals(".txt", StringComparison.OrdinalIgnoreCase) &&
            !ext.Equals(".docx", StringComparison.OrdinalIgnoreCase))
            throw new NotSupportedException("Formato não suportado pelo Writer.");
        if (ext.Equals(".docx", StringComparison.OrdinalIgnoreCase))
        {
            // Use the real ProEdit DOCX editor rather than flattening the document to text.
            // Never overwrite a DOCX with the legacy plain-text save path.
            try
            {
                ShowRichEditor(path);
                Status("DOCX aberto no motor ProEdit; utilize Guardar no editor rico.");
            }
            catch (Exception ex)
            {
                ReportRichEditorError(ex);
                throw;
            }
            return;
        }
        var id = Guid.NewGuid().ToString("N");
        var title = Path.GetFileName(path);
        string text;
        if (ext.Equals(".docx", StringComparison.OrdinalIgnoreCase))
        {
            var doc = await _writer.ImportDocxAsync(id, title, path);
            text = string.Join(Environment.NewLine, doc.Paragraphs.Select(p => p.Text));
            // Do not overwrite DOCX: styles, images and tables are not round-tripped.
            _currentPath = null;
            Status("DOCX importado como texto. Use Exportar DOCX para criar uma cópia; a formatação original não é preservada.");
        }
        else
        {
            text = await File.ReadAllTextAsync(path);
            _currentPath = path;
            Status("TXT aberto: " + path);
        }
        _documentId = id;
        _documentTitle = title;
        _editor.Text = text;
        _dirty = false;
        UpdateTitle();
    }

    private async Task SaveAsync() => await ExecuteAsync(async () =>
    {
        if (_currentPath is null) { await SaveAsAsync(); return; }
        await File.WriteAllTextAsync(_currentPath, _editor.Text ?? "");
        _dirty = false;
        UpdateTitle();
        Status("Documento guardado: " + _currentPath);
    });

    private async Task SaveAsAsync() => await ExecuteAsync(async () =>
    {
        var target = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Guardar texto Writer",
            SuggestedFileName = "Documento.txt",
            DefaultExtension = "txt",
            FileTypeChoices = [new FilePickerFileType("Texto simples") { Patterns = ["*.txt"] }]
        });
        if (target is null) return;
        var path = target.TryGetLocalPath();
        if (path is null) throw new InvalidOperationException("Apenas são suportados ficheiros locais.");
        await File.WriteAllTextAsync(path, _editor.Text ?? "");
        _currentPath = path;
        _documentTitle = System.IO.Path.GetFileName(path);
        _dirty = false;
        UpdateTitle();
        Status("TXT guardado: " + path);
    });

    private async Task ExportDocxAsync() => await ExecuteAsync(async () =>
    {
        var target = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Exportar documento DOCX",
            SuggestedFileName = System.IO.Path.GetFileNameWithoutExtension(_documentTitle) + ".docx",
            DefaultExtension = "docx",
            FileTypeChoices = [new FilePickerFileType("Documento Word") { Patterns = ["*.docx"] }]
        });
        if (target is null) return;
        var path = target.TryGetLocalPath();
        if (path is null) throw new InvalidOperationException("Apenas são suportados ficheiros locais.");
        await SyncDocumentAsync();
        await _writer.ExportDocxAsync(_documentId, path);
        Status("DOCX exportado: " + path + " (texto simples; sem formatação avançada).");
    });
}
