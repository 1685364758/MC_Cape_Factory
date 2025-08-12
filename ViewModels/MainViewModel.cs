using MCCloakFactory.Services;
using MCCloakFactory.ViewModels.Commands;
using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using System.Threading; // 需要这个命名空间

namespace MCCloakFactory.ViewModels
{
    public class MainViewModel : ViewModelBase
    {
        private readonly DialogService _dialogService;
        private readonly ImageProcessingService _imageService;
        private Timer _debounceTimer; // 这就是我们的延迟发射器

        public ObservableCollection<CloakPartViewModel> CloakParts { get; }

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
        public ICommand GenerateCommand { get; }

        public MainViewModel()
        {
            _dialogService = new DialogService();
            _imageService = new ImageProcessingService();
            _debounceTimer = new Timer(_ => GeneratePreview(), null, Timeout.Infinite, Timeout.Infinite);


            CloakParts = new ObservableCollection<CloakPartViewModel>
            {
                new("【前】"), new("【后】"), new("【上】"), new("【下】"), new("【左】"), new("【右】")
            };

            foreach (var part in CloakParts)
            {
                part.PropertyChanged += (s, e) => 
                {
                    if (e.PropertyName == nameof(CloakPartViewModel.ImagePath) || e.PropertyName == nameof(CloakPartViewModel.ColorHex)) 
                    {
                        _debounceTimer.Change(0, Timeout.Infinite); 
                    }
                };
            }

            SelectImageCommand = new RelayCommand(param =>
            {
                if (param is CloakPartViewModel part)
                {
                    var path = _dialogService.OpenFile("图片文件|*.png;*.jpg;*.bmp");
                    if (!string.IsNullOrEmpty(path))
                    {
                        part.ImagePath = path;
                    }
                }
            });

            GenerateCommand = new RelayCommand(_ =>
            {
                var outputPath = _dialogService.SaveFile();
                if (string.IsNullOrEmpty(outputPath)) return;

                var cloakPartInputs = CloakParts.ToDictionary(
                    p => p.Name, 
                    p => new ImageProcessingService.CloakPartInput { ImagePath = p.ImagePath, ColorHex = p.ColorHex }
                );
                var cloakImage = _imageService.GenerateCloak(cloakPartInputs, Resolution);

                if (cloakImage != null)
                {
                    cloakImage.SaveAsPng(outputPath);
                    MessageBox.Show($"披风已保存到：\n{outputPath}", "操，成功了！", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show("你他妈至少选一张图片或者填个颜色啊，傻逼！", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }, _ => CloakParts.Any(p => !string.IsNullOrEmpty(p.ImagePath) || !string.IsNullOrEmpty(p.ColorHex)));
        }

        private void GeneratePreview()
        {
            // 在UI线程上执行，因为计时器是在后台线程调用的
            Application.Current?.Dispatcher.Invoke(() =>
            {
                var cloakPartInputs = CloakParts.ToDictionary(
                    p => p.Name, 
                    p => new ImageProcessingService.CloakPartInput { ImagePath = p.ImagePath, ColorHex = p.ColorHex }
                );
                // 这次，预览图的分辨率是跟着滑块走的！
                var preview = _imageService.GenerateCloak(cloakPartInputs, Resolution);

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
