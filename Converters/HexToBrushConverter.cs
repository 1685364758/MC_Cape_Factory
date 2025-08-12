using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace MCCloakFactory.Converters
{
    public class HexToBrushConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is string hex && !string.IsNullOrEmpty(hex))
            {
                try
                {
                    // 用WPF自带的转换器，稳得一逼
                    return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
                }
                catch
                {
                    // 颜色代码不对，返回透明，这样就不会显示乱七八糟的颜色
                    return Brushes.Transparent;
                }
            }
            // 没颜色就透明，让背景的WhiteSmoke显示出来
            return Brushes.Transparent;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            // 用不着，滚
            throw new NotImplementedException();
        }
    }
}
