using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace SimpleCodeStudio
{
    public class ObservableObject : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string name = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }

    public class RelayCommand : ICommand
    {
        private Func<object, System.Threading.Tasks.Task> executeAsync;
        private Action<object> executeSync;
        private Func<object, bool> canExecute;

        public event EventHandler CanExecuteChanged
        {
            add { CommandManager.RequerySuggested += value; }
            remove { CommandManager.RequerySuggested -= value; }
        }

        // Конструктор для синхронных команд
        public RelayCommand(Action<object> execute, Func<object, bool> canExecute = null)
        {
            this.executeSync = execute;
            this.canExecute = canExecute;
        }

        // Конструктор для async команд
        public RelayCommand(Func<object, System.Threading.Tasks.Task> executeAsync, Func<object, bool> canExecute = null)
        {
            this.executeAsync = executeAsync;
            this.canExecute = canExecute;
        }

        public bool CanExecute(object parameter) => canExecute == null || canExecute(parameter);

        public async void Execute(object parameter)
        {
            if (executeAsync != null)
                await executeAsync(parameter);
            else
                executeSync(parameter);
        }
    }
}
