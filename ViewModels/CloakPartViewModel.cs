namespace MCCloakFactory.ViewModels
{
    public class CloakPartViewModel : ViewModelBase
    {
        public string Name { get; }

        private bool _isUpdating;

        private string? _imagePath;
        public string? ImagePath
        {
            get => _imagePath;
            set
            {
                if (SetProperty(ref _imagePath, value))
                {
                    if (!_isUpdating && !string.IsNullOrEmpty(value))
                    {
                        _isUpdating = true;
                        ColorHex = null; // 选了图，颜色就给老子滚蛋
                        _isUpdating = false;
                    }
                }
            }
        }

        private string? _colorHex;
        public string? ColorHex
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

        public CloakPartViewModel(string name)
        {
            Name = name;
        }
    }
}
