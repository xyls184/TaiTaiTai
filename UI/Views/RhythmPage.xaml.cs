using System.Windows.Controls;
using UI.ViewModels;

namespace UI.Views
{
    /// <summary>
    /// RhythmPage.xaml 的交互逻辑
    /// </summary>
    public partial class RhythmPage : Page
    {
        public RhythmPage(RhythmPageVM vm)
        {
            InitializeComponent();
            DataContext = vm;
        }
    }
}
