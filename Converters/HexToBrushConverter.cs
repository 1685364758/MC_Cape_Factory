using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace MCCapeFactory.Converters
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

    /// <summary>
    /// 新增转换器：把一个0-100的百分比值，转换成0.0-1.0的不透明度值
    /// </summary>
    public class PercentageToOpacityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is int percent)
            {
                // 确保值在0-100之间，然后除以100
                return Math.Max(0, Math.Min(100, percent)) / 100.0;
            }
            if (value is double d) // 滑块可能给double
            {
                 return Math.Max(0, Math.Min(100, d)) / 100.0;
            }
            return 1.0; // 默认完全不透明
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
             if (value is double opacity)
            {
                return (int)(opacity * 100);
            }
            return 100;
        }
    }
}
