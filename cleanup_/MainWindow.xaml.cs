using System;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using WpfControls;

namespace cleanup
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        public static StartupEventArgs Args;
        public MainWindow()
        {
            InitializeComponent();

            ViewModel.Instance.Root = Properties.Settings.Default.LastPath;

            ViewModel.Instance.Cleanup = new ObservableCollection<CleanupPath>()
            {
                //new CleanupPath(){Enable = false, Path = "hello"},
                //new CleanupPath(){Enable = true, Path = "world"}
            };

            TbAuto.Provider = new SuggestionProvider((text) =>
            {
                var dir = System.IO.Path.GetDirectoryName(text);
                var root = System.IO.Path.GetPathRoot(text);
                var file = System.IO.Path.GetFileName(text);
                var d = Directory.GetDirectoryRoot(text);
                var baseDir = string.IsNullOrEmpty(dir) ? root : dir;
                if (!Directory.Exists(baseDir))
                    return Enumerable.Empty<string>();
                var paths = Directory.GetDirectories(baseDir, string.Format("{0}*", file), SearchOption.TopDirectoryOnly);
                return paths;
            });

            Loaded += delegate
            {
                if (Args.Args.Length > 0)
                {
                    //TbAuto.Text = Args.Args[0];.
                    ViewModel.Instance.Root = Args.Args[0];
                    //Keyboard.ClearFocus();
                    TbAuto_OnLostFocus(null, null);
                }
            };
        }


        private async void TbAuto_OnLostFocus(object sender, RoutedEventArgs e)
        {
            await doReload();
        }

        public async Task doReload()
        {

            IsEnabled = false;

            await Task.Delay(TimeSpan.FromMilliseconds(500));
            try
            {
                if (!Directory.Exists(TbAuto.Text))
                    return;

                Properties.Settings.Default.LastPath = TbAuto.Text;
                Properties.Settings.Default.Save();

                var dirs = Directory.GetDirectories(TbAuto.Text, "*", SearchOption.AllDirectories)
                    .Where(dir => System.IO.Path.GetFileName(dir) == "bin" || System.IO.Path.GetFileName(dir) == "obj")
                    .Select(dir => new CleanupPath()
                    { Enable = true, Path = dir });

                ThreadPool.QueueUserWorkItem((o) =>
                {
                    App.Current.Dispatcher.Invoke(() => ViewModel.Instance.Cleanup.Clear());

                    foreach (var cp in dirs)
                    {
                        App.Current.Dispatcher.Invoke(() => ViewModel.Instance.Cleanup.Add(cp));
                    }
                });
            }
            finally
            {
                IsEnabled = true;
            }
        }

        private void ButtonBase_OnClick(object sender, RoutedEventArgs e)
        {
            SaveCurrentPathToHistory();

            foreach (var cleanupPath in ViewModel.Instance.Cleanup.Where(c => c.Enable).ToArray())
            {
                try
                {
                    Directory.Delete(cleanupPath.Path, true);
                    ViewModel.Instance.Cleanup.Remove(cleanupPath);
                }
                catch (Exception exception)
                {
                    MessageBox.Show(exception.Message);
                }
            }
        }

        private async void btnReload_Click(object sender, RoutedEventArgs e)
        {
            await doReload();
        }

        private async void MenuHistory_OnClick(object sender, RoutedEventArgs e)
        {
            var historyWindow = new HistoryWindow(GetHistoryPaths())
            {
                Owner = this
            };

            var result = historyWindow.ShowDialog();
            if (result == true && !string.IsNullOrWhiteSpace(historyWindow.SelectedPath))
            {
                ViewModel.Instance.Root = historyWindow.SelectedPath;
                await doReload();
            }
        }

        private IEnumerable<string> GetHistoryPaths()
        {
            var historyPaths = Properties.Settings.Default.HistoryPaths;
            return historyPaths == null
                ? Enumerable.Empty<string>()
                : historyPaths.Cast<string>();
        }

        private void SaveCurrentPathToHistory()
        {
            var currentPath = (TbAuto.Text ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(currentPath))
                return;

            var historyPaths = Properties.Settings.Default.HistoryPaths;
            if (historyPaths == null)
            {
                historyPaths = new StringCollection();
                Properties.Settings.Default.HistoryPaths = historyPaths;
            }

            if (historyPaths.Cast<string>().Any(path => string.Equals(path, currentPath, StringComparison.OrdinalIgnoreCase)))
                return;

            historyPaths.Add(currentPath);
            Properties.Settings.Default.Save();
        }
    }

    public class ViewModel : INotifyPropertyChanged
    {
        public static ViewModel Instance { get; private set; }
        static ViewModel() { Instance = new ViewModel(); }

        private string root;

        public string Root
        {
            get { return root; }
            set { root = value; propChanged("Root"); }
        }



        private ObservableCollection<CleanupPath> cleanup = new ObservableCollection<CleanupPath>();

        public ObservableCollection<CleanupPath> Cleanup
        {
            get { return cleanup; }
            set { cleanup = value; propChanged("Cleanup"); }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        void propChanged(string prop)
        {
            if (PropertyChanged != null)
                PropertyChanged(this, new PropertyChangedEventArgs(prop));
        }
    }

    public class CleanupPath : INotifyPropertyChanged
    {
        private bool enable;

        public bool Enable
        {
            get { return enable; }
            set { enable = value; propChanged("Enable"); }
        }

        private string path;

        public string Path
        {
            get { return path; }
            set { path = value; propChanged("Path"); }
        }

        public override string ToString()
        {
            return string.Format("{0}{1}", enable ? "on\t" : "off\t", path);
        }

        public event PropertyChangedEventHandler PropertyChanged;

        void propChanged(string prop)
        {
            if (PropertyChanged != null)
                PropertyChanged(this, new PropertyChangedEventArgs(prop));
        }
    }

    public class HistoryWindow : Window
    {
        private readonly List<string> allPaths;
        private readonly TextBox tbFilter;
        private readonly ListBox lstHistory;

        public string SelectedPath { get; private set; }

        public HistoryWindow(IEnumerable<string> historyPaths)
        {
            Title = "Cleanup history";
            Width = 700;
            Height = 450;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            allPaths = (historyPaths ?? Enumerable.Empty<string>())
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(p => p)
                .ToList();

            var grid = new Grid { Margin = new Thickness(10) };
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            tbFilter = new TextBox
            {
                Margin = new Thickness(0, 0, 0, 10),
                ToolTip = "Filtro (supporta * e ?)"
            };
            tbFilter.TextChanged += TbFilter_OnTextChanged;

            lstHistory = new ListBox();
            lstHistory.MouseDoubleClick += LstHistory_OnMouseDoubleClick;
            Grid.SetRow(lstHistory, 1);

            grid.Children.Add(tbFilter);
            grid.Children.Add(lstHistory);

            Content = grid;

            ApplyFilter();
        }

        private void TbFilter_OnTextChanged(object sender, TextChangedEventArgs e)
        {
            ApplyFilter();
        }

        private void LstHistory_OnMouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            var selectedPath = lstHistory.SelectedItem as string;
            if (string.IsNullOrWhiteSpace(selectedPath))
                return;

            SelectedPath = selectedPath;
            DialogResult = true;
            Close();
        }

        private void ApplyFilter()
        {
            var filter = tbFilter.Text;
            IEnumerable<string> filtered;

            if (string.IsNullOrWhiteSpace(filter))
            {
                filtered = allPaths;
            }
            else if (filter.Contains("*") || filter.Contains("?"))
            {
                filtered = allPaths.Where(path => WildcardMatch(path, filter));
            }
            else
            {
                filtered = allPaths.Where(path => path.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0);
            }

            lstHistory.ItemsSource = filtered.ToList();
        }

        private static bool WildcardMatch(string input, string pattern)
        {
            var regexPattern = "^" + Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".") + "$";
            return Regex.IsMatch(input ?? string.Empty, regexPattern, RegexOptions.IgnoreCase);
        }
    }
}
