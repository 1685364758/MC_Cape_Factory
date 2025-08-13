using MCCapeFactory.ViewModels;

namespace MCCapeFactory.ViewModels
{
    public class CapePartViewModel : ViewModelBase
    {
        public string Name { get; }

        private bool _isUpdating;

        // 新增：这才是用户选的原始图，编辑功能永远以它为准
        public string OriginalImagePath { get; private set; }
        
        // 新增：每个部件都有自己的编辑状态，这才是灵魂
        public ImageEditState EditState { get; }

        // 这玩意儿告诉UI，现在是不是有图
        public bool IsImageSelected => !string.IsNullOrEmpty(ImagePath);

        private string _imagePath;
        // 这路径可能是原始图，也可能是编辑后生成的临时图
        public string ImagePath
        {
            get => _imagePath;
            set
            {
                if (SetProperty(ref _imagePath, value))
                {
                    OnPropertyChanged(nameof(IsImageSelected));
                    // 如果设置了图片路径，就把颜色干掉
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
                    // 如果填了颜色，就把图片路径干掉
                    if (!_isUpdating && !string.IsNullOrEmpty(value))
                    {
                        _isUpdating = true;
                        ImagePath = null; // 填了色，图片路径就给老子滚蛋
                        OriginalImagePath = null; // 顺便把原始路径也干掉
                        OnPropertyChanged(nameof(OriginalImagePath));
                        EditState.Reset(); // 选了颜色，之前对图片的编辑状态也得滚蛋
                        _isUpdating = false;
                    }
                }
            }
        }
        
        // 新增一个方法，专门给选文件的时候用，保证俩路径都设置对
        public void SetNewImageFile(string path)
        {
            OriginalImagePath = path;
            OnPropertyChanged(nameof(OriginalImagePath));
            ImagePath = path; // 这会触发上面的set，自动清空颜色
            EditState.Reset(); // 选了新图，之前的编辑状态给老子重置
        }


        public CapePartViewModel(string name)
        {
            Name = name;
            EditState = new ImageEditState(); // 妈的，一出生就得带着状态
        }
    }
}