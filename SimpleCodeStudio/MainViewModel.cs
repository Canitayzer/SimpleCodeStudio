using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;

namespace SimpleCodeStudio
{
    public static class ThemeManager
    {
        private const string DarkUri  = "Themes/DarkTheme.xaml";
        private const string LightUri = "Themes/LightTheme.xaml";

        public static void Apply(bool dark)
        {
            var dicts = Application.Current.Resources.MergedDictionaries;

            for (int i = dicts.Count - 1; i >= 0; i--)
            {
                var src = dicts[i].Source?.OriginalString ?? "";
                if (src.Contains("DarkTheme") || src.Contains("LightTheme"))
                {
                    dicts.RemoveAt(i);
                    break;
                }
            }

            dicts.Insert(0, new ResourceDictionary
            {
                Source = new Uri(dark ? DarkUri : LightUri, UriKind.Relative)
            });
        }
    }

    public class MainViewModel : ObservableObject
    {
        private string _codeText;
        public string CodeText
        {
            get => _codeText;
            set
            {
                _codeText = value;
                OnPropertyChanged();
                RefreshFunctionInspector();
            }
        }

        private string _consoleOutput = "";
        public string ConsoleOutput
        {
            get => _consoleOutput;
            set { _consoleOutput = value; OnPropertyChanged(); }
        }

        private string _inputPrompt = "";
        public string InputPrompt
        {
            get => _inputPrompt;
            set { _inputPrompt = value; OnPropertyChanged(); }
        }

        private string _userInput = "";
        public string UserInput
        {
            get => _userInput;
            set { _userInput = value; OnPropertyChanged(); }
        }

        private bool _isInputActive = false;
        public bool IsInputActive
        {
            get => _isInputActive;
            set { _isInputActive = value; OnPropertyChanged(); }
        }

        private string _statusText = "Готов";
        public string StatusText
        {
            get => _statusText;
            set { _statusText = value; OnPropertyChanged(); }
        }

        private bool _isDark = true;
        public bool IsDark
        {
            get => _isDark;
            set
            {
                _isDark = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ThemeButtonText));
                ThemeChanged?.Invoke(this, _isDark);
            }
        }
        public string ThemeButtonText => IsDark ? "☀ Светлая тема" : "🌙 Тёмная тема";

        public event EventHandler<bool> ThemeChanged;

        public ObservableCollection<VariableItem> Variables { get; } = new();
        public ObservableCollection<string> CallStack { get; } = new();
        public ObservableCollection<string> FunctionList { get; } = new();

        public ICommand RunCommand { get; }
        public ICommand SubmitInputCommand { get; }
        public ICommand ToggleThemeCommand { get; }
        public ICommand SaveCommand { get; }

        private TaskCompletionSource<string> _inputTcs;
        private string _currentFilePath = null;

        public MainViewModel()
        {
            CodeText = "fn fib(n) {\n  if (n <= 1) {\n    return n\n  }\n  return fib(n - 1) + fib(n - 2)\n}\n\nvar count = input(\"Сколько чисел Фибоначчи вывести?\")\nvar i = 0\nwhile (i < count) {\n  print \"fib(\" + i + \") = \" + fib(i)\n  i = i + 1\n}";

            RunCommand         = new RelayCommand(async _ => await ExecuteCodeAsync());
            SubmitInputCommand = new RelayCommand(SubmitInput);
            ToggleThemeCommand = new RelayCommand(_ => ToggleTheme());
            SaveCommand        = new RelayCommand(_ => SaveFile());
        }

        private void ToggleTheme()
        {
            IsDark = !IsDark;
            ThemeManager.Apply(IsDark);
            StatusText = IsDark ? "Тема: Тёмная" : "Тема: Светлая";
        }

        private async Task ExecuteCodeAsync()
        {
            Variables.Clear();
            CallStack.Clear();
            ConsoleOutput = "";
            StatusText = "Выполнение...";

            var interpreter = new LanguageInterpreter();

            interpreter.OnVariableAssigned += (name, val) =>
                Application.Current.Dispatcher.Invoke(() =>
                {
                    for (int i = 0; i < Variables.Count; i++)
                    {
                        if (Variables[i].Name == name)
                        {
                            Variables[i] = new VariableItem
                            {
                                Name  = name,
                                Value = val?.ToString() ?? "null",
                                Type  = val?.GetType().Name ?? "null"
                            };
                            return;
                        }
                    }
                    Variables.Add(new VariableItem
                    {
                        Name  = name,
                        Value = val?.ToString() ?? "null",
                        Type  = val?.GetType().Name ?? "null"
                    });
                });

            interpreter.OnCallStackChanged += (stack) =>
                Application.Current.Dispatcher.Invoke(() =>
                {
                    CallStack.Clear();
                    foreach (var func in stack) CallStack.Add(func);
                });

            interpreter.OnOutput += (msg) =>
                Application.Current.Dispatcher.Invoke(() => ConsoleOutput += msg + "\n");

            interpreter.RequestInputAsync = async (prompt) =>
                await Application.Current.Dispatcher.Invoke(async () =>
                {
                    InputPrompt   = prompt;
                    IsInputActive = true;
                    _inputTcs = new TaskCompletionSource<string>();
                    string result = await _inputTcs.Task;
                    IsInputActive = false;
                    InputPrompt   = "";
                    UserInput     = "";
                    return result;
                });

            await Task.Run(async () => await interpreter.RunAsync(CodeText));

            StatusText = "Выполнение завершено";
        }

        private void SubmitInput(object _)
        {
            if (_inputTcs != null && !_inputTcs.Task.IsCompleted)
                _inputTcs.SetResult(UserInput);
        }

        private void SaveFile()
        {
            if (_currentFilePath == null)
            {
                var dlg = new SaveFileDialog
                {
                    Filter     = "Simple Code Studio (*.scs)|*.scs|Текстовые файлы (*.txt)|*.txt",
                    DefaultExt = "scs",
                    FileName   = "program"
                };
                if (dlg.ShowDialog() != true) return;
                _currentFilePath = dlg.FileName;
            }
            File.WriteAllText(_currentFilePath, CodeText);
            StatusText = $"Сохранено: {Path.GetFileName(_currentFilePath)}";
        }

        public void SetCodeTextSilent(string value)
        {
            _codeText = value;
            RefreshFunctionInspector();
        }

        private void RefreshFunctionInspector()
        {
            var fns = LanguageInterpreter.ExtractFunctions(CodeText ?? "");
            Application.Current?.Dispatcher.Invoke(() =>
            {
                FunctionList.Clear();
                foreach (var fn in fns) FunctionList.Add(fn);
            });
        }
    }
}
