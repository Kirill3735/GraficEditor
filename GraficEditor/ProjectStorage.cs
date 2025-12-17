using System.IO;
using System.Text;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Shapes;
using System.Xml;

namespace GraficEditor
{
    public static class ProjectStorage
    {
        public static void Save(Canvas canvas, string filePath)
        {
            string xaml = XamlWriter.Save(canvas);
            File.WriteAllText(filePath, xaml, Encoding.UTF8);
        }

        public static void Load(Canvas targetCanvas, string filePath)
        {
            string xaml = File.ReadAllText(filePath, Encoding.UTF8);

            using (var stringReader = new StringReader(xaml))
            using (var xmlReader = XmlReader.Create(stringReader))
            {
                var loadedCanvas = (Canvas)XamlReader.Load(xmlReader);

                targetCanvas.Children.Clear();
                foreach (var element in loadedCanvas.Children)
                {
                    if (element is Shape shape)
                    {
                        var copy = ShapeHelper.CloneShape(shape);
                        targetCanvas.Children.Add(copy);
                    }
                }
            }
        }
    }
}
