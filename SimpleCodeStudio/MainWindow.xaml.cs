using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Xml;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Highlighting.Xshd;

namespace SimpleCodeStudio
{
    public partial class MainWindow : Window
    {
        private bool _isSyncing = false;

        public MainWindow()
        {
            InitializeComponent();
            Loaded += OnLoaded;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            SetupHighlighting();
            SetupEditorSync();
            ApplyEditorTheme(isDark: true);

            if (DataContext is MainViewModel vm)
                CodeEditor.Text = vm.CodeText ?? "";
        }

        private void SetupHighlighting()
        {
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                string resourceName = asm.GetName().Name + ".SCS.xshd";

                using Stream s = asm.GetManifestResourceStream(resourceName)
                    ?? throw new InvalidOperationException($"Ресурс не найден: {resourceName}");
                using XmlReader reader = new XmlTextReader(s);

                IHighlightingDefinition def =
                    HighlightingLoader.Load(reader, HighlightingManager.Instance);
                HighlightingManager.Instance.RegisterHighlighting("SCS", new[] { ".scs" }, def);

                CodeEditor.SyntaxHighlighting = def;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[AvalonEdit] Ошибка загрузки подсветки: {ex.Message}");
            }

            CodeEditor.Options.ConvertTabsToSpaces  = true;
            CodeEditor.Options.IndentationSize      = 2;
            CodeEditor.Options.ShowTabs             = false;
            CodeEditor.Options.HighlightCurrentLine = true;
        }

        private void ApplyEditorTheme(bool isDark)
        {
            if (isDark)
            {
                CodeEditor.Background            = new SolidColorBrush(Color.FromRgb(0x1E, 0x1E, 0x1E));
                CodeEditor.Foreground            = new SolidColorBrush(Color.FromRgb(0xD4, 0xD4, 0xD4));
                CodeEditor.LineNumbersForeground = new SolidColorBrush(Color.FromRgb(0x60, 0x60, 0x60));
                CodeEditor.TextArea.TextView.CurrentLineBackground =
                    new SolidColorBrush(Color.FromArgb(0x1E, 0xFF, 0xFF, 0xFF));
            }
            else
            {
                CodeEditor.Background            = new SolidColorBrush(Colors.White);
                CodeEditor.Foreground            = new SolidColorBrush(Color.FromRgb(0x1E, 0x1E, 0x1E));
                CodeEditor.LineNumbersForeground = new SolidColorBrush(Color.FromRgb(0x99, 0x99, 0x99));
                CodeEditor.TextArea.TextView.CurrentLineBackground =
                    new SolidColorBrush(Color.FromArgb(0x1E, 0x00, 0x7A, 0xCC));
            }
        }

        private void SetupEditorSync()
        {
            if (DataContext is not MainViewModel vm) return;

            CodeEditor.TextChanged += (_, _) =>
            {
                if (_isSyncing) return;
                _isSyncing = true;
                vm.SetCodeTextSilent(CodeEditor.Text);
                _isSyncing = false;
            };

            vm.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName != nameof(MainViewModel.CodeText)) return;
                if (_isSyncing) return;
                if (vm.CodeText == CodeEditor.Text) return;

                _isSyncing = true;
                CodeEditor.Text = vm.CodeText ?? "";
                _isSyncing = false;
            };

            vm.ThemeChanged += (_, isDark) => ApplyEditorTheme(isDark);
        }

        private void InputBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                (DataContext as MainViewModel)?.SubmitInputCommand.Execute(null);
                e.Handled = true;
            }
        }
    }
}
