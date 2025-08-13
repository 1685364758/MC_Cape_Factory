using MCCapeFactory.Services;
using MCCapeFactory.ViewModels.Commands;
using MCCapeFactory.Views;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using System.Threading;

namespace MCCapeFactory.ViewModels
{
    public class MainViewModel : ViewModelBase
    {
        private readonly DialogService _dialogService;
        private readonly ImageProcessingService _imageService;
        private Timer _debounceTimer; // 这就是我们的延迟发射器

        public ObservableCollection<CapePartViewModel> CapeParts { get; }

        private int _resolution = 64;
        public int Resolution
        {
            get => _resolution;
            set
            {
                if (SetProperty(ref _resolution, value))
                {
                    // 别他妈一动就射，给老子等200毫秒
                    _debounceTimer.Change(200, Timeout.Infinite);
                }
            }
        }

        private BitmapImage _previewImage;
        public BitmapImage PreviewImage
        {
            get => _previewImage;
            private set => SetProperty(ref _previewImage, value); // 改成private，只能内部设置
        }

        public ICommand SelectImageCommand { get; }
        public ICommand EditCommand { get; } // 新加的编辑命令
        public ICommand GenerateCommand { get; }

        public MainViewModel()
        {
            _dialogService = new DialogService();
            _imageService = new ImageProcessingService();
            _debounceTimer = new Timer(_ => GeneratePreview(), null, Timeout.Infinite, Timeout.Infinite);


            CapeParts = new ObservableCollection<CapePartViewModel>
            {
                new("【前】"), new("【后】"), new("【上】"), new("【下】"), new("【左】"), new("【右】")
            };

            foreach (var part in CapeParts)
            {
                part.PropertyChanged += (s, e) => 
                {
                    if (e.PropertyName == nameof(CapePartViewModel.ImagePath) || e.PropertyName == nameof(CapePartViewModel.ColorHex)) 
                    {
                        _debounceTimer.Change(0, Timeout.Infinite); 
                    }
                };
            }

            SelectImageCommand = new RelayCommand(param =>
            {
                if (param is CapePartViewModel part)
                {
                    var path = _dialogService.OpenFile("图片文件|*.png;*.jpg;*.bmp");
                    if (!string.IsNullOrEmpty(path))
                    {
                        // 用新方法，保证原始路径被正确记录下来
                        part.SetNewImageFile(path);
                    }
                }
            });

            // 这就是新加的编辑命令的逻辑
            EditCommand = new RelayCommand(param =>
            {
                // 现在我们用 OriginalImagePath 来创建编辑器，确保每次都从原图开始
                if (param is CapePartViewModel part && !string.IsNullOrEmpty(part.OriginalImagePath) && File.Exists(part.OriginalImagePath))
                {
                    // 创建新窗口的ViewModel，用的是原始图片路径，这才是关键
                    // 并且，把这个部件的编辑状态(part.EditState)也他妈一起传进去！
                    var editViewModel = new EditViewModel(part.OriginalImagePath, part.EditState);

                    // 创建新窗口，并把ViewModel喂给它
                    var editWindow = new EditWindow
                    {
                        Title = $"编辑 - {part.Name}", // 窗口标题现在显示部件名，避免误解
                        Owner = Application.Current.MainWindow, // 让新窗口属于主窗口，不会乱跑
                        DataContext = editViewModel // 关键：把ViewModel传给View
                    };

                    // 用ShowDialog()，这下主窗口就动不了了，操
                    // 如果用户点了“确定”(DialogResult == true)，就更新图片路径
                    if (editWindow.ShowDialog() == true)
                    {
                        // 编辑完了，只更新用于显示的 ImagePath，别他妈动 OriginalImagePath
                        part.ImagePath = editViewModel.EditedImagePath;
                    }
                }
            },
            // 这个命令能不能用，就看你有没有选中一个带图的部件
            param => param is CapePartViewModel part && !string.IsNullOrEmpty(part.ImagePath));

            GenerateCommand = new RelayCommand(_ =>
            {
                var outputPath = _dialogService.SaveFile();
                if (string.IsNullOrEmpty(outputPath)) return;

                var CapePartInputs = CapeParts.ToDictionary(
                    p => p.Name, 
                    p => new ImageProcessingService.CapePartInput { ImagePath = p.ImagePath, ColorHex = p.ColorHex }
                );
                var CapeImage = _imageService.GenerateCape(CapePartInputs, Resolution);

                if (CapeImage != null)
                {
                    CapeImage.SaveAsPng(outputPath);
                    MessageBox.Show($"披风已保存到：\n{outputPath}", "操，成功了！", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show("你他妈至少选一张图片或者填个颜色啊，傻逼！", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }, _ => CapeParts.Any(p => !string.IsNullOrEmpty(p.ImagePath) || !string.IsNullOrEmpty(p.ColorHex)));
        }

        private void GeneratePreview()
        {
            // 在UI线程上执行，因为计时器是在后台线程调用的
            Application.Current?.Dispatcher.Invoke(() =>
            {
                var CapePartInputs = CapeParts.ToDictionary(
                    p => p.Name, 
                    p => new ImageProcessingService.CapePartInput { ImagePath = p.ImagePath, ColorHex = p.ColorHex }
                );
                // 这次，预览图的分辨率是跟着滑块走的！
                var preview = _imageService.GenerateCape(CapePartInputs, Resolution);

                if (preview == null)
                {
                    PreviewImage = null;
                    return;
                }

                using var ms = new MemoryStream();
                preview.Save(ms, new PngEncoder());
                ms.Position = 0;

                var bitmapImage = new BitmapImage();
                bitmapImage.BeginInit();
                bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
                bitmapImage.StreamSource = ms;
                bitmapImage.EndInit();
                bitmapImage.Freeze();

                PreviewImage = bitmapImage;
            });
        }
    }
}