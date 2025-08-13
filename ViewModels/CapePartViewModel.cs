using MCCapeFactory.ViewModels;

namespace MCCapeFactory.ViewModels
{
    public class CapePartViewModel : ViewModelBase
    {
        public string Name { get; }

        private bool _isUpdating;
        
        // 每个部件都有自己的编辑状态，这才是灵魂
        public ImageEditState EditState { get; }

        // 这玩意儿告诉UI，现在是不是有图
        public bool IsImageSelected => !string.IsNullOrEmpty(ImagePath);

        private string _imagePath;
        // 这路径永远是用户选的原始图
        public string ImagePath
        {
            get => _imagePath;
            set
            {
                // 当你给老子一个新图片路径的时候，我就当你选了个新图
                // 之前对这个部件的所有编辑状态都得滚蛋，颜色也得滚蛋
                if (SetProperty(ref _imagePath, value))
                {
                    OnPropertyChanged(nameof(IsImageSelected));
                    if (!_isUpdating && !string.IsNullOrEmpty(value))
                    {
                        _isUpdating = true;
                        ColorHex = null; // 选了图，颜色就给老子滚蛋
                        EditState.Reset(); // 选了新图，之前的编辑状态也给老子重置
                        _isUpdating = false;
                    }
                }
            }
        }

        private string _colorHex;
        public string ColorHex
        {
            get => _colorHex;
            set
            {
                if (SetProperty(ref _colorHex, value))
                {
                    // 如果填了颜色，就把图片路径干掉
                    if (!_isUpdating && !string.IsNullOrEmpty(value))
                    {
                        _isUpdating = true;
                        ImagePath = null; // 填了色，图片路径就给老子滚蛋
                        // ImagePath的setter会把EditState重置，所以这里不用管了
                        _isUpdating = false;
                    }
                }
            }
        }

        public CapePartViewModel(string name)
        {
            Name = name;
            EditState = new ImageEditState(); // 妈的，一出生就得带着状态
        }
    }
}