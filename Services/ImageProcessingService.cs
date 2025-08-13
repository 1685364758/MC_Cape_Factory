using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using System.IO;
using System;
using System.Collections.Generic;
using MCCapeFactory.ViewModels;

namespace MCCapeFactory.Services
{
    public class ImageProcessingService
    {
        // 定义一个类来封装每个部分的数据，可以是图片路径也可以是颜色
        public class CapePartInput
        {
            public string ImagePath { get; set; }
            public string ColorHex { get; set; }
            // 新增：把这个部件的编辑状态也传进来
            public ImageEditState EditState { get; set; }
        }

        // 这次，我们用你提供的那个神圣的SVG布局
        public Image GenerateCape(Dictionary<string, CapePartInput> CapePartInputs, int finalWidth)
        {
            // 保证2:1的比例，操，这是关键
            int finalHeight = finalWidth / 2;

            // 这是MC标准64x32披风贴图上每个部分的精确坐标和尺寸
            // 我们会根据这个基准来缩放所有东西
            var layout = new Dictionary<string, Rectangle>
            {
                { "【上】", new Rectangle(1, 0, 10, 1) },
                { "【下】", new Rectangle(11, 0, 10, 1) },
                { "【左】", new Rectangle(0, 1, 1, 16) },
                { "【前】", new Rectangle(1, 1, 10, 16) },
                { "【右】", new Rectangle(11, 1, 1, 16) },
                { "【后】", new Rectangle(12, 1, 10, 16) }
            };

            using var finalImage = new Image<Rgba32>(finalWidth, finalHeight);
            bool imageDrawn = false;

            // 计算缩放比例
            double scaleX = finalWidth / 64.0;
            double scaleY = finalHeight / 32.0;

            // 操，.NET Framework 这老逼样的不支持在 foreach 里解构 KeyValuePair
            // 改成老实巴交的循环
            foreach (var pair in layout)
            {
                var name = pair.Key;
                var baseRect = pair.Value;

                if (CapePartInputs.TryGetValue(name, out var input) && input != null)
                {
                    // 计算这个部分在最终画布上的目标矩形
                    var targetRect = new Rectangle(
                        (int)Math.Round(baseRect.X * scaleX),
                        (int)Math.Round(baseRect.Y * scaleY),
                        (int)Math.Round(baseRect.Width * scaleX),
                        (int)Math.Round(baseRect.Height * scaleY)
                    );

                    // 如果目标尺寸是0，那还处理个鸡巴，跳过
                    if (targetRect.Width == 0 || targetRect.Height == 0) continue;

                    // 优先用图片
                    if (!string.IsNullOrEmpty(input.ImagePath) && File.Exists(input.ImagePath))
                    {
                        using var partImage = Image.Load(input.ImagePath);

                        // 关键改动：在处理图片前，先检查有没有编辑指令
                        if (input.EditState != null && input.EditState.IsEdited)
                        {
                            // 1. 应用裁剪 (如果启用了)
                            if (input.EditState.IsCroppingEnabled && !input.EditState.RelativeCropRectangle.IsEmpty)
                            {
                                var relRect = input.EditState.RelativeCropRectangle;
                                // 把相对坐标转换成绝对像素坐标
                                var cropRect = new Rectangle(
                                    (int)(relRect.X * partImage.Width),
                                    (int)(relRect.Y * partImage.Height),
                                    (int)(relRect.Width * partImage.Width),
                                    (int)(relRect.Height * partImage.Height)
                                );
                                // 保证裁剪框不他妈的超出原图范围
                                cropRect.Intersect(partImage.Bounds());
                                
                                if (cropRect.Width > 0 && cropRect.Height > 0)
                                {
                                    partImage.Mutate(x => x.Crop(cropRect));
                                }
                            }

                            // 2. 应用不透明度
                            float opacity = input.EditState.OpacityPercent / 100f;
                            partImage.Mutate(x => x.Opacity(opacity));
                            
                            // 未来如果添加了旋转等功能，也在这里加代码
                        }

                        // 缩放用户提供的图片到目标尺寸，用最近邻插值，保持像素感
                        partImage.Mutate(x => x.Resize(targetRect.Width, targetRect.Height, KnownResamplers.NearestNeighbor));
                        
                        // 把处理好的部分画到最终的画布上
                        finalImage.Mutate(ctx => ctx.DrawImage(partImage, targetRect.Location, 1f));
                        imageDrawn = true;
                    }
                    // 没图片就用颜色
                    else if (!string.IsNullOrEmpty(input.ColorHex) && Rgba32.TryParseHex(input.ColorHex, out var color))
                    {
                        // 直接用颜色值创建Image对象，这比之前的方法更直接，也不需要Drawing包
                        using (var colorFill = new Image<Rgba32>(Configuration.Default, targetRect.Width, targetRect.Height, color))
                        {
                            // 把上了色的临时图像画到最终画布的指定位置
                            finalImage.Mutate(ctx => ctx.DrawImage(colorFill, targetRect.Location, 1f));
                        }
                        imageDrawn = true;
                    }
                }
            }

            return imageDrawn ? finalImage.Clone() : null;
        }
    }
}