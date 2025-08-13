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
            // 这地方以后会处理图片编辑的结果
            // 现在，把DialogResult设成true，代表“操作成功”，然后关掉窗口
            this.DialogResult = true;
        }
    }
}