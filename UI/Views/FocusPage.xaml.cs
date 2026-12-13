using UI.Controls;
using UI.ViewModels;

namespace UI.Views
{
    /// <summary>
    /// FocusPage.xaml 的交互逻辑
    /// </summary>
    public partial class FocusPage : TPage
    {
        public FocusPage(FocusPageVM vm)
        {
            InitializeComponent();
            DataContext = vm;
        }
    }
}
