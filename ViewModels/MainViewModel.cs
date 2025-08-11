using MCCloakFactory.Services;
using MCCloakFactory.ViewModels.Commands;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq; // 加上这行，以防万一
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using SixLabors.ImageSharp; // 核心库
using SixLabors.ImageSharp.Formats.Png; // 修复错误的关键引用

namespace MCCloakFactory.ViewModels
{
    public class MainViewModel : ViewModelBase
    {
        private readonly DialogService _dialogService;
        private readonly ImageProcessingService _imageService;

        public ObservableCollection<CloakPartViewModel> CloakParts { get; }

        private int _resolution = 64;
        public int Resolution
        {
            get => _resolution;
            set
            {
                if (SetProperty(ref _resolution, value))
                {
                    GeneratePreview();
                }
            }
        }

        private BitmapImage? _previewImage;
        public BitmapImage? PreviewImage
        {
            get => _previewImage;
            set => SetProperty(ref _previewImage, value);
        }

        public ICommand SelectImageCommand { get; }
        public ICommand GenerateCommand { get; }

        public MainViewModel()
        {
            _dialogService = new DialogService();
            _imageService = new ImageProcessingService();

            CloakParts = new ObservableCollection<CloakPartViewModel>
            {
                new("【前】"), new("【后】"), new("【上】"), new("【下】"), new("【左】"), new("【右】")
            };

            foreach (var part in CloakParts)
            {
                part.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(CloakPartViewModel.ImagePath)) GeneratePreview(); };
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

                var imagePaths = CloakParts.ToDictionary(p => p.Name, p => p.ImagePath ?? "");
                var cloakImage = _imageService.GenerateCloak(imagePaths, Resolution);

                if (cloakImage != null)
                {
                    // 看好了，傻逼！就这一行改动！用这个明确的方法，编译器就没法犯贱了！
                    cloakImage.SaveAsPng(outputPath); 
                    MessageBox.Show($"披风已保存到：\n{outputPath}", "操，成功了！", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show("你他妈至少选一张图片啊，傻逼！", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }, _ => CloakParts.Any(p => !string.IsNullOrEmpty(p.ImagePath))); // 只有选了图，生成按钮才能按
        }

        private void GeneratePreview()
        {
            var imagePaths = CloakParts.ToDictionary(p => p.Name, p => p.ImagePath ?? "");
            var preview = _imageService.GenerateCloak(imagePaths, 64);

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
        }
    }
}