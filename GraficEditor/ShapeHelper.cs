using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace GraficEditor
{
    public static class ShapeHelper
    {
        public static Shape CloneShape(Shape shape)
        {
            switch (shape)
            {
                case Rectangle rect:
                    return CloneRectangle(rect);
                case Ellipse ellipse:
                    return CloneEllipse(ellipse);
                case Line line:
                    return CloneLine(line);
                case Polygon polygon:
                    return ClonePolygon(polygon);
                default:
                    throw new NotSupportedException($"Тип фигуры {shape.GetType().Name} не поддерживается.");
            }
        }

        private static Rectangle CloneRectangle(Rectangle source)
        {
            var rect = new Rectangle
            {
                Width = source.Width,
                Height = source.Height,
                StrokeThickness = source.StrokeThickness,
                Stroke = source.Stroke?.Clone(),
                Fill = source.Fill?.Clone()
            };

            Canvas.SetLeft(rect, Canvas.GetLeft(source));
            Canvas.SetTop(rect, Canvas.GetTop(source));

            return rect;
        }

        private static Ellipse CloneEllipse(Ellipse source)
        {
            var ellipse = new Ellipse
            {
                Width = source.Width,
                Height = source.Height,
                StrokeThickness = source.StrokeThickness,
                Stroke = source.Stroke?.Clone(),
                Fill = source.Fill?.Clone()
            };

            Canvas.SetLeft(ellipse, Canvas.GetLeft(source));
            Canvas.SetTop(ellipse, Canvas.GetTop(source));

            return ellipse;
        }

        private static Line CloneLine(Line source)
        {
            return new Line
            {
                X1 = source.X1,
                Y1 = source.Y1,
                X2 = source.X2,
                Y2 = source.Y2,
                StrokeThickness = source.StrokeThickness,
                Stroke = source.Stroke?.Clone()
            };
        }

        private static Polygon ClonePolygon(Polygon source)
        {
            return new Polygon
            {
                Stroke = source.Stroke?.Clone(),
                Fill = source.Fill?.Clone(),
                StrokeThickness = source.StrokeThickness,
                Points = new PointCollection(source.Points)
            };
        }

        public static Rect GetBounds(Shape shape)
        {
            if (shape is Line line)
            {
                double minX = Math.Min(line.X1, line.X2);
                double maxX = Math.Max(line.X1, line.X2);
                double minY = Math.Min(line.Y1, line.Y2);
                double maxY = Math.Max(line.Y1, line.Y2);
                return new Rect(new Point(minX, minY), new Point(maxX, maxY));
            }

            if (shape is Polygon polygon)
            {
                double minX = double.MaxValue;
                double maxX = double.MinValue;
                double minY = double.MaxValue;
                double maxY = double.MinValue;

                foreach (var p in polygon.Points)
                {
                    if (p.X < minX) minX = p.X;
                    if (p.X > maxX) maxX = p.X;
                    if (p.Y < minY) minY = p.Y;
                    if (p.Y > maxY) maxY = p.Y;
                }

                if (minX == double.MaxValue) return Rect.Empty;
                return new Rect(new Point(minX, minY), new Point(maxX, maxY));
            }

            double left = Canvas.GetLeft(shape);
            double top = Canvas.GetTop(shape);
            if (double.IsNaN(left)) left = 0;
            if (double.IsNaN(top)) top = 0;

            return new Rect(left, top, shape.Width, shape.Height);
        }
    }
}
