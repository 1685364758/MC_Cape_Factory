using MCCapeFactory.ViewModels;
using System.Windows;

namespace MCCapeFactory.Views
{
    /// <summary>
    /// Interaction logic for EditWindow.xaml
    /// </summary>
    public partial class EditWindow : Window
    {
        public EditWindow()
        {
            InitializeComponent();
        }

        private void OkButton_Click(object sender, RoutedEventArgs e)
        {
            // 获取ViewModel并执行保存操作
            if (this.DataContext is EditViewModel viewModel)
            {
                viewModel.SaveChanges();
                // 把DialogResult设成true，代表“操作成功”，然后关掉窗口
                this.DialogResult = true;
            }
            else
            {
                // 如果没有DataContext或者类型不对，就当做取消操作
                this.DialogResult = false;
            }
        }
    }
}
