using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;

namespace cleanup
{
    public partial class HistoryWindow : Window
    {
        private readonly List<string> allPaths;

        public HistoryWindow(IEnumerable<string> historyPaths)
        {
            InitializeComponent();

            allPaths = (historyPaths ?? Enumerable.Empty<string>())
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(p => p)
                .ToList();

            ApplyFilter();
        }

        private void TbFilter_OnTextChanged(object sender, TextChangedEventArgs e)
        {
            ApplyFilter();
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
