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
                if (value == _resolution) return;

                // 先他妈验证了再说
                if (value < 64)
                {
                    MessageBox.Show($"宽度必须大于等于 64 像素，你输的 {value} 是个什么鸡巴玩意儿？", "尺寸太小", MessageBoxButton.OK, MessageBoxImage.Warning);
                    OnPropertyChanged(nameof(Resolution)); // 强制UI滚回去
                    return;
                }

                if (value % 4 != 0)
                {
                    string message;
                    if (value % 2 != 0)
                    {
                        message = $"宽度 {value} 不是2的倍数。";
                    }
                    else 
                    {
                        message = $"高度 {value / 2} 不是2的倍数。";
                    }
                    message += "\n为了不出错，宽度和高度都必须是2的倍数（即宽度是4的倍数），给老子改！";

                    MessageBox.Show(message, "无效尺寸", MessageBoxButton.OK, MessageBoxImage.Warning);
                    OnPropertyChanged(nameof(Resolution)); // 强制UI滚回去
                    return;
                }
                
                // 验证通过，再更新
                if (SetProperty(ref _resolution, value))
                {
                    // 别他妈一动就射，给老子等一会儿
                    _debounceTimer.Change(300, Timeout.Infinite);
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
                        // 直接设置图片路径，ViewModel内部会处理好重置编辑状态等逻辑
                        part.ImagePath = path;
                    }
                }
            });

            // 这就是新加的编辑命令的逻辑
            EditCommand = new RelayCommand(param =>
            {
                // 现在逻辑简单了，只要有图片路径就能编辑
                if (param is CapePartViewModel part && !string.IsNullOrEmpty(part.ImagePath) && File.Exists(part.ImagePath))
                {
                    // 把图片路径和它对应的“编辑状态”对象一起传给编辑器
                    var editViewModel = new EditViewModel(part.ImagePath, part.EditState);

                    var editWindow = new EditWindow
                    {
                        Title = $"编辑 - {part.Name}",
                        Owner = Application.Current.MainWindow,
                        DataContext = editViewModel
                    };

                    // 显示窗口。当用户点“确定”后，editViewModel会更新part.EditState。
                    // 关键修复：检查对话框是不是点了“确定”关的
                    if (editWindow.ShowDialog() == true)
                    {
                        // 用户在编辑窗口点了“确定”，说明状态可能已经变了
                        // 妈的，得手动触发一次预览刷新
                        _debounceTimer.Change(0, Timeout.Infinite);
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
                    // 现在，我们把编辑状态(EditState)也一起打包，交给图片处理服务
                    // 这样处理服务在生成最终图片时，才知道要不要加特效
                    p => new ImageProcessingService.CapePartInput { ImagePath = p.ImagePath, ColorHex = p.ColorHex, EditState = p.EditState }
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
                    // 预览也一样，也要把编辑状态考虑进去，这样预览才是最终效果
                    p => new ImageProcessingService.CapePartInput { ImagePath = p.ImagePath, ColorHex = p.ColorHex, EditState = p.EditState }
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