using System.Windows.Controls;
using UI.ViewModels;

namespace UI.Views
{
    /// <summary>
    /// FocusPage.xaml 的交互逻辑
    /// </summary>
    public partial class FocusPage : Page
    {
        public FocusPage(FocusPageVM vm)
        {
            InitializeComponent();
            DataContext = vm;
        }
    }
}
