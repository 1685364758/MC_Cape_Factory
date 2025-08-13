namespace MCCapeFactory.ViewModels
{
    public class CapePartViewModel : ViewModelBase
    {
        public string Name { get; }

        private bool _isUpdating;

        // 这玩意儿告诉UI，现在是不是有图
        public bool IsImageSelected => !string.IsNullOrEmpty(ImagePath);

        private string _imagePath;
        public string ImagePath
        {
            get => _imagePath;
            set
            {
                if (SetProperty(ref _imagePath, value))
                {
                    // ImagePath 变了，IsImageSelected 的值也肯定变了，通知UI更新
                    OnPropertyChanged(nameof(IsImageSelected));
                    if (!_isUpdating && !string.IsNullOrEmpty(value))
                    {
                        _isUpdating = true;
                        ColorHex = null; // 选了图，颜色就给老子滚蛋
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
                    if (!_isUpdating && !string.IsNullOrEmpty(value))
                    {
                        _isUpdating = true;
                        ImagePath = null; // 填了色，图片路径就给老子滚蛋
                        _isUpdating = false;
                    }
                }
            }
        }

        public CapePartViewModel(string name)
        {
            Name = name;
        }
    }
}
