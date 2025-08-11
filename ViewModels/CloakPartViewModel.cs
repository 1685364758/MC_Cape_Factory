namespace MCCloakFactory.ViewModels
{
    public class CloakPartViewModel : ViewModelBase
    {
        public string Name { get; }
        
        private string? _imagePath;
        public string? ImagePath
        {
            get => _imagePath;
            set => SetProperty(ref _imagePath, value);
        }

        public CloakPartViewModel(string name)
        {
            Name = name;
        }
    }
}