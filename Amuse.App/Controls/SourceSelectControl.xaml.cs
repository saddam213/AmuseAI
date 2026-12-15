using System.Windows;
using TensorStack.WPF.Controls;

namespace Amuse.App.Controls
{
    /// <summary>
    /// Interaction logic for SourceSelectControl.xaml
    /// </summary>
    public partial class SourceSelectControl : BaseControl
    {
        private VerticalAlignment _textVerticalAlignment = VerticalAlignment.Center;
        private HorizontalAlignment _textHorizontalAlignment = HorizontalAlignment.Center;

        /// <summary>
        /// Initializes a new instance of the <see cref="SourceSelectControl"/> class.
        /// </summary>
        public SourceSelectControl()
        {
            InitializeComponent();
        }

        public static readonly DependencyProperty IsMultiSelectProperty = DependencyProperty.Register(nameof(IsMultiSelect), typeof(bool), typeof(SourceSelectControl));
        public static readonly DependencyProperty IsSourceRequiredProperty = DependencyProperty.Register(nameof(IsSourceRequired), typeof(bool), typeof(SourceSelectControl), new PropertyMetadata(true));
        public static readonly DependencyProperty SourceCountProperty = DependencyProperty.Register(nameof(SourceCount), typeof(int), typeof(SourceSelectControl), new PropertyMetadata(4));
        public static readonly DependencyProperty IsSource1SelectedProperty = DependencyProperty.Register(nameof(IsSource1Selected), typeof(bool), typeof(SourceSelectControl));
        public static readonly DependencyProperty IsSource2SelectedProperty = DependencyProperty.Register(nameof(IsSource2Selected), typeof(bool), typeof(SourceSelectControl));
        public static readonly DependencyProperty IsSource3SelectedProperty = DependencyProperty.Register(nameof(IsSource3Selected), typeof(bool), typeof(SourceSelectControl));
        public static readonly DependencyProperty IsSource4SelectedProperty = DependencyProperty.Register(nameof(IsSource4Selected), typeof(bool), typeof(SourceSelectControl));
        public static readonly DependencyProperty IsSource5SelectedProperty = DependencyProperty.Register(nameof(IsSource5Selected), typeof(bool), typeof(SourceSelectControl));
        public static readonly DependencyProperty SourceText1Property = DependencyProperty.Register(nameof(SourceText1), typeof(string), typeof(SourceSelectControl), new PropertyMetadata("Source 1"));
        public static readonly DependencyProperty SourceText2Property = DependencyProperty.Register(nameof(SourceText2), typeof(string), typeof(SourceSelectControl), new PropertyMetadata("Source 2"));
        public static readonly DependencyProperty SourceText3Property = DependencyProperty.Register(nameof(SourceText3), typeof(string), typeof(SourceSelectControl), new PropertyMetadata("Source 3"));
        public static readonly DependencyProperty SourceText4Property = DependencyProperty.Register(nameof(SourceText4), typeof(string), typeof(SourceSelectControl), new PropertyMetadata("Source 4"));
        public static readonly DependencyProperty SourceText5Property = DependencyProperty.Register(nameof(SourceText5), typeof(string), typeof(SourceSelectControl), new PropertyMetadata("Source 5"));

        public bool IsMultiSelect
        {
            get { return (bool)GetValue(IsMultiSelectProperty); }
            set { SetValue(IsMultiSelectProperty, value); }
        }

        public bool IsSourceRequired
        {
            get { return (bool)GetValue(IsSourceRequiredProperty); }
            set { SetValue(IsSourceRequiredProperty, value); }
        }

        public int SourceCount
        {
            get { return (int)GetValue(SourceCountProperty); }
            set { SetValue(SourceCountProperty, value); }
        }

        public bool IsSource1Selected
        {
            get { return (bool)GetValue(IsSource1SelectedProperty); }
            set { SetValue(IsSource1SelectedProperty, value); }
        }

        public bool IsSource2Selected
        {
            get { return (bool)GetValue(IsSource2SelectedProperty); }
            set { SetValue(IsSource2SelectedProperty, value); }
        }

        public bool IsSource3Selected
        {
            get { return (bool)GetValue(IsSource3SelectedProperty); }
            set { SetValue(IsSource3SelectedProperty, value); }
        }

        public bool IsSource4Selected
        {
            get { return (bool)GetValue(IsSource4SelectedProperty); }
            set { SetValue(IsSource4SelectedProperty, value); }
        }

        public bool IsSource5Selected
        {
            get { return (bool)GetValue(IsSource5SelectedProperty); }
            set { SetValue(IsSource5SelectedProperty, value); }
        }

        public string SourceText1
        {
            get { return (string)GetValue(SourceText1Property); }
            set { SetValue(SourceText1Property, value); }
        }

        public string SourceText2
        {
            get { return (string)GetValue(SourceText2Property); }
            set { SetValue(SourceText2Property, value); }
        }

        public string SourceText3
        {
            get { return (string)GetValue(SourceText3Property); }
            set { SetValue(SourceText3Property, value); }
        }

        public string SourceText4
        {
            get { return (string)GetValue(SourceText4Property); }
            set { SetValue(SourceText4Property, value); }
        }

        public string SourceText5
        {
            get { return (string)GetValue(SourceText5Property); }
            set { SetValue(SourceText5Property, value); }
        }

        public VerticalAlignment TextVerticalAlignment
        {
            get { return _textVerticalAlignment; }
            set { SetProperty(ref _textVerticalAlignment, value); }
        }

        public HorizontalAlignment TextHorizontalAlignment
        {
            get { return _textHorizontalAlignment; }
            set { SetProperty(ref _textHorizontalAlignment, value); }
        }


        private void Source1_CheckedChanged(object sender, RoutedEventArgs e)
        {
            UpdateSelection(1, SourceToggle1.IsChecked == true);
        }


        private void Source2_CheckedChanged(object sender, RoutedEventArgs e)
        {
            UpdateSelection(2, SourceToggle2.IsChecked == true);
        }


        private void Source3_CheckedChanged(object sender, RoutedEventArgs e)
        {
            UpdateSelection(3, SourceToggle3.IsChecked == true);
        }


        private void Source4_CheckedChanged(object sender, RoutedEventArgs e)
        {
            UpdateSelection(4, SourceToggle4.IsChecked == true);
        }


        private void Source5_CheckedChanged(object sender, RoutedEventArgs e)
        {
            UpdateSelection(5, SourceToggle5.IsChecked == true);
        }


        /// <summary>
        /// Updates the other sources for a source that changed: with multi select the sources before a selected one are selected too
        /// and the ones after an unselected one are not, otherwise only one is selected.
        /// </summary>
        /// <param name="source">The number of the source.</param>
        /// <param name="isSelected">if set to <c>true</c> the source is selected.</param>
        private void UpdateSelection(int source, bool isSelected)
        {
            if (IsMultiSelect && isSelected)
            {
                SetSelection(1, source - 1, true);
            }
            else if (IsMultiSelect)
            {
                SetSelection(source + 1, 5, false);
            }
            else if (isSelected)
            {
                SetSelection(1, source - 1, false);
                SetSelection(source + 1, 5, false);
            }
        }


        /// <summary>
        /// Selects or unselects a range of sources.
        /// </summary>
        /// <param name="first">The number of the first source.</param>
        /// <param name="last">The number of the last source.</param>
        /// <param name="isSelected">if set to <c>true</c> the sources are selected.</param>
        private void SetSelection(int first, int last, bool isSelected)
        {
            if (first <= 1 && last >= 1)
                IsSource1Selected = isSelected;
            if (first <= 2 && last >= 2)
                IsSource2Selected = isSelected;
            if (first <= 3 && last >= 3)
                IsSource3Selected = isSelected;
            if (first <= 4 && last >= 4)
                IsSource4Selected = isSelected;
            if (first <= 5 && last >= 5)
                IsSource5Selected = isSelected;
        }
    }
}
