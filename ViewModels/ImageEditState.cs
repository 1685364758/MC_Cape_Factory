using System.Windows; // 用WPF的Rect，因为它用double，适合存相对坐标

namespace MCCapeFactory.ViewModels
{
    /// <summary>
    /// 这个狗东西专门用来装一个图片部件的所有编辑状态。
    /// 比如不透明度、裁剪信息等等。
    /// 它是非破坏性编辑的核心，只记录指令，不改变原文件。
    /// </summary>
    public class ImageEditState : ViewModelBase
    {
        private int _opacityPercent = 100;
        public int OpacityPercent
        {
            get => _opacityPercent;
            set => SetProperty(ref _opacityPercent, value);
        }

        private bool _isCroppingEnabled = false;
        public bool IsCroppingEnabled
        {
            get => _isCroppingEnabled;
            set => SetProperty(ref _isCroppingEnabled, value);
        }

        private bool _keepAspectRatio = false;
        public bool KeepAspectRatio
        {
            get => _keepAspectRatio;
            set => SetProperty(ref _keepAspectRatio, value);
        }

        private bool _clampToImageBounds = true; // 默认就给你限制住，省得你乱搞
        public bool ClampToImageBounds
        {
            get => _clampToImageBounds;
            set => SetProperty(ref _clampToImageBounds, value);
        }

        /// <summary>
        /// 存储裁剪框的相对坐标和大小 (0.0 to 1.0)。
        /// 比如 X=0.1, Y=0.1, Width=0.5, Height=0.5 
        /// 意思就是从图片的(10%, 10%)位置开始，切一个宽高都是图片50%的区域。
        /// 这样存，不管你预览窗口怎么缩放，裁剪的位置都他妈是对的。
        /// </summary>
        public Rect RelativeCropRectangle { get; set; } = Rect.Empty;

        // 检查一下到底改了没，没改就别浪费性能
        public bool IsEdited => OpacityPercent != 100 || (IsCroppingEnabled && !RelativeCropRectangle.IsEmpty);

        /// <summary>
        /// 一键还原所有编辑状态，回到最初的纯洁。
        /// </summary>
        public void Reset()
        {
            OpacityPercent = 100;
            IsCroppingEnabled = false;
            KeepAspectRatio = false;
            ClampToImageBounds = true; // 重置的时候也把它变回默认值
            RelativeCropRectangle = Rect.Empty;
        }
    }
}