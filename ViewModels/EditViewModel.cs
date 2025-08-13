using MCCapeFactory.ViewModels.Commands;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Processing;
using System;
using System.IO;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace MCCapeFactory.ViewModels
{
    public class EditViewModel : ViewModelBase
    {
        private readonly string _originalImagePath;
        // 编辑后图片的最终路径，可能是原路径，也可能是新生成的临时文件路径
        public string EditedImagePath { get; private set; }

        private BitmapImage _previewImage;
        public BitmapImage PreviewImage
        {
            get => _previewImage;
            private set => SetProperty(ref _previewImage, value);
        }

        private int _opacityPercent = 100;
        public int OpacityPercent
        {
            get => _opacityPercent;
            set
            {
                // 确保值在0-100之间
                var clampedValue = Math.Max(0, Math.Min(100, value));
                if (SetProperty(ref _opacityPercent, clampedValue))
                {
                    UpdatePreview();
                }
            }
        }
        
        public ICommand ResetCommand { get; }

        public EditViewModel(string imagePath)
        {
            _originalImagePath = imagePath;
            EditedImagePath = imagePath; // 默认情况下，最终路径就是原始路径
            ResetCommand = new RelayCommand(_ => Reset());
            UpdatePreview();
        }

        private void Reset()
        {
            OpacityPercent = 100;
        }

        private void UpdatePreview()
        {
            if (string.IsNullOrEmpty(_originalImagePath) || !File.Exists(_originalImagePath))
            {
                PreviewImage = null;
                return;
            }
            
            try
            {
                using var image = Image.Load(_originalImagePath);
            
                // 应用不透明度
                float opacity = OpacityPercent / 100f;
                // Opacity(0)会使图片全透明，看不见，所以我们给个最低值，让他能看见个轮廓
                image.Mutate(x => x.Opacity(opacity < 0.01f ? 0.01f : opacity));

                // 将ImageSharp的Image对象转换成WPF能用的BitmapImage
                using var ms = new MemoryStream();
                image.Save(ms, new PngEncoder());
                ms.Position = 0;
            
                var bitmapImage = new BitmapImage();
                bitmapImage.BeginInit();
                bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
                bitmapImage.StreamSource = ms;
                bitmapImage.EndInit();
                bitmapImage.Freeze(); // 关键一步，防止跨线程访问问题

                PreviewImage = bitmapImage;
            }
            catch (Exception)
            {
                // 如果图片加载失败（比如不是有效的图片文件），就啥也不显示
                PreviewImage = null;
            }
        }

        public void SaveChanges()
        {
            // 如果啥都没改，就没必要创建新文件了，直接用原图
            if (OpacityPercent == 100) 
            {
                EditedImagePath = _originalImagePath;
                return;
            }
            
            if (string.IsNullOrEmpty(_originalImagePath) || !File.Exists(_originalImagePath)) return;

            try
            {
                using var image = Image.Load(_originalImagePath);

                float opacity = OpacityPercent / 100f;
                image.Mutate(x => x.Opacity(opacity));
            
                // 保存到临时文件，这样就不会覆盖掉用户的原图，操，这才是专业的做法
                var tempDir = Path.Combine(Path.GetTempPath(), "MCCapeFactory");
                Directory.CreateDirectory(tempDir); // 确保临时文件夹存在
                var tempPath = Path.Combine(tempDir, $"{Guid.NewGuid()}.png");
            
                image.SaveAsPng(tempPath);
                EditedImagePath = tempPath; // 更新最终路径为这个新创建的临时文件
            }
            catch (Exception)
            {
                // 如果保存过程中出错了，就当无事发生，还是用原图
                EditedImagePath = _originalImagePath;
            }
        }
    }
}
