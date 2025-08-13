using MCCapeFactory.ViewModels.Commands;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Processing;
using System;
using System.IO;
using System.Windows.Input;
using System.Windows.Media.Imaging;
// 新增引用，为了用他妈的计时器
using System.Threading;

namespace MCCapeFactory.ViewModels
{
    // 新增：一个专门用来装编辑状态的狗东西，这样就能记住上次改了啥
    public class ImageEditState
    {
        public int OpacityPercent { get; set; } = 100;
        // 以后有新功能（比如旋转、裁剪），往这里加就行

        // 检查一下到底改了没，没改就别浪费性能生成新文件
        public bool IsEdited => OpacityPercent != 100;

        public void Reset()
        {
            OpacityPercent = 100;
        }
    }


    public class EditViewModel : ViewModelBase
    {
        private readonly string _originalImagePath;
        private readonly ImageEditState _editState; // 从外面传进来的状态，这才是精髓
        private readonly Timer _debounceTimer; // 防手贱的延迟计时器，别他妈一动就卡

        // 编辑后图片的最终路径，可能是原路径，也可能是新生成的临时文件路径
        public string EditedImagePath { get; private set; }

        private BitmapImage _previewImage;
        public BitmapImage PreviewImage
        {
            get => _previewImage;
            private set => SetProperty(ref _previewImage, value);
        }

        private int _opacityPercent;
        public int OpacityPercent
        {
            get => _opacityPercent;
            set
            {
                // 确保值在0-100之间
                var clampedValue = Math.Max(0, Math.Min(100, value));
                if (SetProperty(ref _opacityPercent, clampedValue))
                {
                    // 别急着更新，让子弹飞一会儿，150毫秒足够了
                    // 这样就不会在拖动滑块时卡成PPT
                    _debounceTimer.Change(150, Timeout.Infinite);
                }
            }
        }
        
        public ICommand ResetCommand { get; }

        // 构造函数现在要吃进一个 ImageEditState 对象
        public EditViewModel(string imagePath, ImageEditState editState)
        {
            _originalImagePath = imagePath;
            _editState = editState;
            EditedImagePath = imagePath; // 默认情况下，最终路径就是原始路径

            // 初始化计时器，让它在后台线程调用UpdatePreview
            _debounceTimer = new Timer(_ => UpdatePreview(), null, Timeout.Infinite, Timeout.Infinite);

            ResetCommand = new RelayCommand(_ => Reset());
            
            // 把保存的状态加载到界面上
            LoadStateFromModel();

            // 第一次打开，直接更新一次预览图
            UpdatePreview();
        }

        // 从状态对象加载数据到ViewModel的属性
        private void LoadStateFromModel()
        {
            // 直接操作私有字段，免得触发set里的逻辑
            _opacityPercent = _editState.OpacityPercent;
            // 手动通知UI更新
            OnPropertyChanged(nameof(OpacityPercent));
        }

        private void Reset()
        {
            // 重置状态对象，然后从它重新加载数据
            _editState.Reset();
            LoadStateFromModel();
            // 重置操作，需要立刻响应，不等计时器了
            _debounceTimer.Change(0, Timeout.Infinite);
        }

        private void UpdatePreview()
        {
            // 计时器是在后台线程跑的，操，更新UI必须滚回UI线程
            System.Windows.Application.Current?.Dispatcher.Invoke(() =>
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
            });
        }

        public void SaveChanges()
        {
            // 第一步：把当前界面的值存回状态对象，下次打开就记住了
            _editState.OpacityPercent = this.OpacityPercent;

            // 第二步：检查到底改了没，没改就直接用原图，别浪费感情
            if (!_editState.IsEdited) 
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