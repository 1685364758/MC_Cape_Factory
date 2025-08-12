using Microsoft.Win32;
using System;

namespace MCCloakFactory.Services
{
    public class DialogService
    {
        public string OpenFile(string filter = "所有文件 (*.*)|*.*")
        {
            var dialog = new OpenFileDialog
            {
                Filter = filter
            };
            return dialog.ShowDialog() == true ? dialog.FileName : null;
        }

        public string SaveFile(string filter = "PNG 图片 (*.png)|*.png")
        {
            var dialog = new SaveFileDialog
            {
                Filter = filter,
                DefaultExt = ".png"
            };
            return dialog.ShowDialog() == true ? dialog.FileName : null;
        }
    }
}
