using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace MCCloakFactory.Views
{
    public partial class MainWindow : Window
    {
        private Point _lastMousePosition;
        private bool _isPanning;
        private readonly ScaleTransform _scaleTransform;
        private readonly TranslateTransform _translateTransform;

        public MainWindow()
        {
            InitializeComponent();
            var group = (TransformGroup)PreviewImageElement.RenderTransform;
            _scaleTransform = (ScaleTransform)group.Children[0];
            _translateTransform = (TranslateTransform)group.Children[1];
        }

        private void PreviewBorder_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            var zoomFactor = 1.1;
            if (e.Delta < 0)
            {
                zoomFactor = 1 / zoomFactor;
            }

            Point mousePos = e.GetPosition(PreviewBorder);
            
            var currentScale = _scaleTransform.ScaleX;
            var newScale = currentScale * zoomFactor;

            // 限制缩放，别他妈缩得没影了或者大得撑破天
            if (newScale < 0.1) newScale = 0.1;
            if (newScale > 20) newScale = 20;

            _scaleTransform.ScaleX = newScale;
            _scaleTransform.ScaleY = newScale;
            
            // 让图像以鼠标为中心缩放，这他妈是关键的数学
            _translateTransform.X = mousePos.X - (mousePos.X - _translateTransform.X) * zoomFactor;
            _translateTransform.Y = mousePos.Y - (mousePos.Y - _translateTransform.Y) * zoomFactor;
        }

        private void PreviewBorder_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2) // 双击给老子滚回原位
            {
                _scaleTransform.ScaleX = 1;
                _scaleTransform.ScaleY = 1;
                _translateTransform.X = 0;
                _translateTransform.Y = 0;
                return;
            }

            _lastMousePosition = e.GetPosition(PreviewBorder);
            _isPanning = true;
            PreviewBorder.CaptureMouse();
            Cursor = Cursors.ScrollAll;
        }

        private void PreviewBorder_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            _isPanning = false;
            PreviewBorder.ReleaseMouseCapture();
            Cursor = Cursors.Arrow;
        }

        private void PreviewBorder_MouseMove(object sender, MouseEventArgs e)
        {
            if (_isPanning)
            {
                Point currentMousePosition = e.GetPosition(PreviewBorder);
                Vector delta = currentMousePosition - _lastMousePosition;
                _translateTransform.X += delta.X;
                _translateTransform.Y += delta.Y;
                _lastMousePosition = currentMousePosition;
            }
        }
    }
}