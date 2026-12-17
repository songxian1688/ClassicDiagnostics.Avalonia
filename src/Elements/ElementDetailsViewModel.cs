using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Reflection;
using Avalonia.Controls.Metadata;
using Avalonia.Threading;
using ClassicDiagnostics.Avalonia.Elements.Properties;
using ClassicDiagnostics.Avalonia.Elements.Properties.Services;
using ClassicDiagnostics.Avalonia.Elements.Properties.ViewModels;
using ClassicDiagnostics.Avalonia.Elements.Styles;
using ClassicDiagnostics.Avalonia.Elements.Trees;
using ClassicDiagnostics.Avalonia.ViewModels;
using DataGridCollectionView = Avalonia.Collections.DataGridCollectionView;

namespace ClassicDiagnostics.Avalonia.Elements;

internal class ElementDetailsViewModel : ReactiveViewModelBase, IClassesChangedListener
{
    public bool CanNavigateToParentProperty => false;

    public ElementsTreeViewModel TreePage { get; }

    public DataGridCollectionView? PropertiesView => PropertyExplorer.RootObjectColumn?.PropertiesView;

    public ObservableCollection<ValueFrameViewModel> AppliedFrames { get; }

    public ObservableCollection<StyleClassViewModel> Classes { get; }

    public ObservableCollection<PseudoClassViewModel> PseudoClasses { get; }

    public bool HasStyleClassSection => _styledElement is not null;

    public object SelectedEntity => _avaloniaObject;

    public string? SelectedEntityName => PropertyExplorer.RootObjectColumn?.Title;

    public string? SelectedEntityType => _avaloniaObject.ToString();

    /// <summary>
    /// XAML source location (file:line:col) if available via XamlSourceInfo.
    /// </summary>
    public string? XamlSourceLocation { get; }

    /// <summary>
    /// Full source location (fullpath:line,col) shown in tooltip.
    /// </summary>
    public string? XamlSourceFullPath { get; }

    /// <summary>
    /// Sends the selected element's XAML source location to the local VS Code
    /// extension (Avalonia DevTools Jump) over TCP so it opens the file at that position.
    /// </summary>
    public void OpenInVSCode()
    {
        var location = GetXamlSourceInfoCore(_avaloniaObject);
        if (location is null)
        {
            return;
        }

        var (uri, line, col) = location.Value;
        var payload = System.Text.Json.JsonSerializer.Serialize(new
        {
            path = uri.LocalPath,
            line,
            col
        }) + "\n";

        _ = Task.Run(async () =>
        {
            try
            {
                using var client = new System.Net.Sockets.TcpClient();
                await client.ConnectAsync(System.Net.IPAddress.Loopback, 17890);
                var bytes = System.Text.Encoding.UTF8.GetBytes(payload);
                await client.GetStream().WriteAsync(bytes);
                await client.GetStream().FlushAsync();
            }
            catch (Exception exception)
            {
                DevToolsDiagnostics.Report(exception, "Failed to send source location to VS Code (is the Avalonia DevTools Jump extension running?).");
            }
        });
    }

    public PropertyViewModel? SelectedProperty
    {
        get => PropertyExplorer.RootObjectColumn?.SelectedProperty;
        set
        {
            if (PropertyExplorer.RootObjectColumn is { } rootColumn)
            {
                rootColumn.SelectedProperty = value;
            }
        }
    }

    public bool FreezeFrames
    {
        get;
        set => SetProperty(ref field, value);
    }

    public bool ShowInactiveFrames
    {
        get;
        set => SetProperty(ref field, value);
    }

    public string? FramesStatus
    {
        get;
        set => SetProperty(ref field, value);
    }

    public ElementLayoutViewModel? Layout { get; }

    public PropertyExplorerViewModel PropertyExplorer { get; }

    public string? ClassEditError
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public string NewClassName
    {
        get;
        set => SetProperty(ref field, value);
    } = string.Empty;

    public string? PseudoClassEditError
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public string NewPseudoClassName
    {
        get;
        set => SetProperty(ref field, value);
    } = string.Empty;

    private readonly AvaloniaObject _avaloniaObject;
    private readonly IPinnedPropertyStore _pinnedProperties;
    private readonly StyledElement? _styledElement;
    private bool _showImplementedInterfaces;

    public ElementDetailsViewModel(ElementsTreeViewModel treePage, AvaloniaObject avaloniaObject, IPinnedPropertyStore pinnedProperties)
    {
        _avaloniaObject = avaloniaObject;
        _pinnedProperties = pinnedProperties;
        _styledElement = avaloniaObject as StyledElement;
        TreePage = treePage;
        Layout = avaloniaObject is Visual visual ? new ElementLayoutViewModel(visual) : null;
        PropertyExplorer = new PropertyExplorerViewModel(
            new PropertyColumnFactory(
                PropertyInspector.Default,
                () => new PropertyInspectionOptions(_showImplementedInterfaces, _pinnedProperties),
                () => TreePage.MainView.ShowDetailsPropertyType,
                TogglePinnedProperty));

        PropertyExplorer.OpenRoot(_avaloniaObject, GetRootTitle());
        _avaloniaObject.PropertyChanged += HandleRootPropertyChanged;

        var sourceLocation = GetXamlSourceInfoCore(_avaloniaObject);
        if (sourceLocation is { } loc)
        {
            XamlSourceLocation = $"{GetDisplayPath(loc.Uri.LocalPath)}:{loc.Line},{loc.Col}";
            XamlSourceFullPath = $"{loc.Uri.LocalPath}:{loc.Line},{loc.Col}";
        }

        AppliedFrames = [];
        Classes = [];
        PseudoClasses = [];

        if (_styledElement is not null)
        {
            _styledElement.Classes.AddListener(this);
            RefreshClasses();

            var pseudoClassAttributes = _styledElement.GetType().GetCustomAttributes<PseudoClassesAttribute>(true);

            foreach (var classAttribute in pseudoClassAttributes)
            {
                foreach (var className in classAttribute.PseudoClasses)
                {
                    AddPseudoClassViewModel(className);
                }
            }
            AddActivePseudoClasses();

            var clipboard = TopLevel.GetTopLevel(_avaloniaObject as Visual)?.Clipboard;

            foreach (var appliedStyle in _styledElement.GetValueStoreDiagnostic().AppliedFrames.OrderBy(s => s.Priority))
            {
                AppliedFrames.Add(new ValueFrameViewModel(_styledElement, appliedStyle, clipboard));
            }

            UpdateStyles();
        }

        if (_avaloniaObject is INotifyPropertyChanged notifyPropertyChanged)
        {
            notifyPropertyChanged.PropertyChanged += HandleRootPropertyChanged;
        }
    }

    void IClassesChangedListener.Changed()
    {
        RefreshClasses();
        AddActivePseudoClasses();

        if (!FreezeFrames)
        {
            Dispatcher.UIThread.Post(UpdateStyles);
        }
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);

        if (e.PropertyName == nameof(FreezeFrames))
        {
            if (!FreezeFrames)
            {
                UpdateStyles();
            }
        }
    }

    public void UpdateStyleFilters()
    {
        foreach (var style in AppliedFrames)
        {
            var hasVisibleSetter = false;

            foreach (var setter in style.Setters)
            {
                setter.IsVisible = TreePage.SettersFilter.Filter(setter.Name);

                hasVisibleSetter |= setter.IsVisible;
            }

            style.IsVisible = hasVisibleSetter;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (!disposing)
        {
            base.Dispose(disposing);
            return;
        }

        if (_avaloniaObject is INotifyPropertyChanged notifyPropertyChanged)
        {
            notifyPropertyChanged.PropertyChanged -= HandleRootPropertyChanged;
        }

        _avaloniaObject.PropertyChanged -= HandleRootPropertyChanged;
        PropertyExplorer.Dispose();

        if (_styledElement is not null)
        {
            _styledElement.Classes.RemoveListener(this);
        }

        base.Dispose(disposing);
    }

    public void AddClass()
    {
        if (_styledElement is null)
        {
            return;
        }

        var className = NormalizeClassName(NewClassName);
        if (className.Length == 0)
        {
            ClassEditError = "Class name is required.";
            return;
        }

        if (className.StartsWith(':'))
        {
            ClassEditError = "Pseudo classes must be added in the Pseudo Classes section.";
            return;
        }

        if (_styledElement.Classes.Contains(className))
        {
            ClassEditError = $"Class '{className}' already exists.";
            return;
        }

        try
        {
            _styledElement.Classes.Add(className);
            NewClassName = string.Empty;
            ClassEditError = null;
            RefreshClasses();
        }
        catch (Exception exception)
        {
            ClassEditError = exception.Message;
            DevToolsDiagnostics.Report(exception, $"Failed to add class '{className}'.");
        }
    }

    public void AddPseudoClass()
    {
        if (_styledElement is null)
        {
            return;
        }

        var pseudoClassName = NormalizePseudoClassName(NewPseudoClassName);
        if (pseudoClassName.Length <= 1)
        {
            PseudoClassEditError = "Pseudo class name is required.";
            return;
        }

        var pseudoClass = AddPseudoClassViewModel(pseudoClassName);
        pseudoClass.IsActive = true;
        if (pseudoClass.Error is not null)
        {
            PseudoClassEditError = pseudoClass.Error;
            return;
        }

        NewPseudoClassName = string.Empty;
        PseudoClassEditError = null;
    }

    internal void RemoveClass(StyleClassViewModel styleClass)
    {
        if (_styledElement is null)
        {
            return;
        }

        try
        {
            _styledElement.Classes.Remove(styleClass.Name);
            ClassEditError = null;
            RefreshClasses();
        }
        catch (Exception exception)
        {
            ClassEditError = exception.Message;
            DevToolsDiagnostics.Report(exception, $"Failed to remove class '{styleClass.Name}'.");
        }
    }

    private void HandleRootPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        Layout?.ControlPropertyChanged(sender, e);
    }

    private void HandleRootPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!FreezeFrames)
        {
            Dispatcher.UIThread.Post(UpdateStyles);
        }
    }

    private void UpdateStyles()
    {
        var activeCount = 0;

        foreach (var style in AppliedFrames)
        {
            style.Update();

            if (style.IsActive)
            {
                activeCount++;
            }
        }

        var propertyBuckets = new Dictionary<AvaloniaProperty, List<SetterViewModel>>();

        foreach (var style in AppliedFrames.Reverse())
        {
            if (!style.IsActive)
            {
                continue;
            }

            foreach (var setter in style.Setters)
            {
                if (propertyBuckets.TryGetValue(setter.Property, out var setters))
                {
                    foreach (var otherSetter in setters)
                    {
                        otherSetter.IsActive = false;
                    }

                    setter.IsActive = true;

                    setters.Add(setter);
                }
                else
                {
                    setter.IsActive = true;

                    setters = new List<SetterViewModel> { setter };

                    propertyBuckets.Add(setter.Property, setters);
                }
            }
        }

        foreach (var pseudoClass in PseudoClasses)
        {
            pseudoClass.Update();
        }

        FramesStatus = $"Value Frames ({activeCount}/{AppliedFrames.Count} active)";
    }

    private PseudoClassViewModel AddPseudoClassViewModel(string name)
    {
        var normalizedName = NormalizePseudoClassName(name);
        if (PseudoClasses.FirstOrDefault(x => x.Name == normalizedName) is { } existing)
        {
            return existing;
        }

        var pseudoClass = new PseudoClassViewModel(normalizedName, _styledElement!);
        PseudoClasses.Add(pseudoClass);
        return pseudoClass;
    }

    private void AddActivePseudoClasses()
    {
        if (_styledElement is null)
        {
            return;
        }

        foreach (var className in _styledElement.Classes.Where(x => x.StartsWith(':')))
        {
            AddPseudoClassViewModel(className).Update();
        }
    }

    private void RefreshClasses()
    {
        if (_styledElement is null)
        {
            return;
        }

        Classes.Clear();
        foreach (var className in _styledElement.Classes.Where(x => !x.StartsWith(':')).OrderBy(x => x))
        {
            Classes.Add(new StyleClassViewModel(className, this));
        }
    }

    private static string NormalizeClassName(string? className)
    {
        var normalizedName = className?.Trim() ?? string.Empty;
        return normalizedName.StartsWith('.') ? normalizedName[1..].Trim() : normalizedName;
    }

    private static string NormalizePseudoClassName(string? pseudoClassName)
    {
        var normalizedName = pseudoClassName?.Trim() ?? string.Empty;
        return normalizedName.StartsWith(':') ? normalizedName : $":{normalizedName}";
    }

    public void NavigateToSelectedProperty()
    {
        PropertyExplorer.OpenSelectedFromRoot();
    }

    public void NavigateToParentProperty()
    {
    }

    internal void SelectProperty(AvaloniaProperty property)
    {
        PropertyExplorer.SelectPropertyInRoot(property);
    }

    internal void UpdatePropertiesView(bool showImplementedInterfaces)
    {
        _showImplementedInterfaces = showImplementedInterfaces;
        PropertyExplorer.OpenRoot(_avaloniaObject, GetRootTitle());
        RaisePropertyChanged(nameof(PropertiesView));
        RaisePropertyChanged(nameof(SelectedEntityName));
    }

    public void TogglePinnedProperty(object parameter)
    {
        if (parameter is PropertyViewModel property)
        {
            TogglePinnedProperty(property);
        }
    }

    private void TogglePinnedProperty(PropertyViewModel property)
    {
        property.IsPinned = _pinnedProperties.Toggle(property.FullName);
        PropertyExplorer.RefreshViews();
    }

    private string GetRootTitle()
    {
        return (_avaloniaObject as Control)?.Name ?? _avaloniaObject.GetType().GetTypeName();
    }

    /// <summary>
    /// Returns a path relative to the repository/application root when possible,
    /// so same-named files in different folders remain distinguishable.
    /// </summary>
    private static string GetDisplayPath(string fullPath)
    {
        try
        {
            var root = GetRootDirectory();
            if (root is null)
            {
                return fullPath;
            }

            var relative = Path.GetRelativePath(root, fullPath);
            // Use separators that are readable regardless of OS.
            return relative.Replace('\\', '/');
        }
        catch
        {
            // Fall through to absolute path.
        }

        return fullPath;
    }

    private static string? _rootDirectory;

    private static string? GetRootDirectory()
    {
        if (_rootDirectory is not null)
        {
            return _rootDirectory;
        }

        // Prefer a git repository root (covers source-served projects).
        var dir = AppContext.BaseDirectory;
        while (!string.IsNullOrEmpty(dir))
        {
            if (File.Exists(Path.Combine(dir, ".git")) || Directory.Exists(Path.Combine(dir, ".git")))
            {
                _rootDirectory = dir;
                return _rootDirectory;
            }

            var parent = Path.GetDirectoryName(dir);
            if (parent is null || parent == dir)
            {
                break;
            }

            dir = parent;
        }

        // No repository root found (published app): keep absolute paths.
        _rootDirectory = null;
        return null;
    }

    private static (Uri Uri, int Line, int Col)? GetXamlSourceInfoCore(AvaloniaObject obj)
    {
        try
        {
            var markupAsm = Assembly.Load("Avalonia.Markup.Xaml");
            var sourceInfoType = markupAsm?.GetType("Avalonia.Markup.Xaml.Diagnostics.XamlSourceInfo");
            if (sourceInfoType == null) return null;

            var getMethod = sourceInfoType.GetMethod("GetXamlSourceInfo", new[] { typeof(object) });
            if (getMethod == null) return null;

            var info = getMethod.Invoke(null, new object[] { obj });
            if (info == null) return null;

            var uriProp = sourceInfoType.GetProperty("SourceUri");
            var lineProp = sourceInfoType.GetProperty("LineNumber");
            var posProp = sourceInfoType.GetProperty("LinePosition");

            var uri = uriProp?.GetValue(info) as Uri;
            var line = lineProp?.GetValue(info) as int? ?? 1;
            var col = posProp?.GetValue(info) as int? ?? 1;

            if (uri == null || !uri.IsFile) return null;

            return (uri, line, col);
        }
        catch
        {
            return null;
        }
    }
}