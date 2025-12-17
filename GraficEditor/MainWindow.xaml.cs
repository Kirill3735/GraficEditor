using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace GraficEditor
{
    public partial class MainWindow : Window
    {
        private enum ToolMode
        {
            None,
            Select,
            Rectangle,
            Ellipse,
            Line,
            Polygon
        }

        private ToolMode _toolMode = ToolMode.Rectangle;
        // Переменные для рисования фигур
        private Shape _drawingShape;
        private Point _drawStartPoint;
        private bool _isDrawingShape;
        // Координаты для перемещения фигур
        private Polygon _drawingPolygon;
        private readonly PointCollection _polygonPoints = new PointCollection();
        private bool _isDrawingPolygon;

        private Shape _selectedShape;

        private bool _isDraggingShape;
        private Point _dragStartPoint;
        private double _dragStartLeft;
        private double _dragStartTop;

        private double _dragLineX1, _dragLineY1, _dragLineX2, _dragLineY2;

        private List<Point> _dragPolygonPoints;

        private double _zoomFactor = 1.0;
        private const double ZoomStep = 0.1;
        private const double MaxZoomFactor = 3.0;
		
		// Логический (виртуальный) размер холста. Нужен для корректного Fit/Clamp при зуме.
		// Если Width/Height у Canvas не заданы, WPF хранит там NaN и расчёты ломаются.
		private const double DefaultCanvasWidth = 1600;
		private const double DefaultCanvasHeight = 1200;

		private double CanvasLogicalWidth => (!double.IsNaN(drawCanvas.Width) && drawCanvas.Width > 0)
			? drawCanvas.Width
			: DefaultCanvasWidth;
		private double CanvasLogicalHeight => (!double.IsNaN(drawCanvas.Height) && drawCanvas.Height > 0)
			? drawCanvas.Height
			: DefaultCanvasHeight;

		private bool IsPointInsideCanvas(Point p)
		{
			return p.X >= 0 && p.Y >= 0 && p.X <= CanvasLogicalWidth && p.Y <= CanvasLogicalHeight;
		}

		private Point ClampPointToCanvas(Point p)
		{
			return new Point(
				Clamp(p.X, 0, CanvasLogicalWidth),
				Clamp(p.Y, 0, CanvasLogicalHeight));
		}

		private void EnsureCanvasSize()
		{
			if (double.IsNaN(drawCanvas.Width) || drawCanvas.Width <= 0)
				drawCanvas.Width = DefaultCanvasWidth;
			if (double.IsNaN(drawCanvas.Height) || drawCanvas.Height <= 0)
				drawCanvas.Height = DefaultCanvasHeight;
		}

        private bool _isPanningView;
        private Point _panStartViewPoint;
        private double _panStartTranslateX;
        private double _panStartTranslateY;

        private readonly UndoManager _undoManager = new UndoManager(5);

        private bool _isUpdatingColorControls;

        public MainWindow()
        {
            InitializeComponent();
        }

        private  double Clamp(double value, double min, double max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        private void OnWindowLoaded(object sender, RoutedEventArgs e)
        {
            InitColorComboBox(cbStrokeColor, false);
            InitColorComboBox(cbFillColor, true);

            SetToolMode(btnRectangle, ToolMode.Rectangle);

			EnsureCanvasSize();

            _zoomFactor = 1.0;
            ApplyZoomToView();
        }

        private void OnViewHostSizeChanged(object sender, SizeChangedEventArgs e)
        {
			EnsureCanvasSize();
            ApplyZoomToView();
        }

        private void InitColorComboBox(ComboBox comboBox, bool includeTransparent)
        {
            comboBox.Items.Clear();

            if (includeTransparent)
                comboBox.Items.Add(new ComboBoxItem { Content = "Нет заливки", Tag = "Transparent" });

            comboBox.Items.Add(new ComboBoxItem { Content = "Чёрный", Tag = "Black" });
            comboBox.Items.Add(new ComboBoxItem { Content = "Белый", Tag = "White" });
            comboBox.Items.Add(new ComboBoxItem { Content = "Красный", Tag = "Red" });
            comboBox.Items.Add(new ComboBoxItem { Content = "Зелёный", Tag = "Green" });
            comboBox.Items.Add(new ComboBoxItem { Content = "Синий", Tag = "Blue" });
            comboBox.Items.Add(new ComboBoxItem { Content = "Жёлтый", Tag = "Yellow" });
            comboBox.Items.Add(new ComboBoxItem { Content = "Голубой", Tag = "LightBlue" });
            comboBox.Items.Add(new ComboBoxItem { Content = "Фиолетовый", Tag = "Magenta" });
            comboBox.Items.Add(new ComboBoxItem { Content = "Серый", Tag = "Gray" });
            comboBox.Items.Add(new ComboBoxItem { Content = "Оранжевый", Tag = "Orange" });

            comboBox.SelectedIndex = 0;
        }

        private Brush GetStrokeBrush()
        {
            var item = cbStrokeColor.SelectedItem as ComboBoxItem;
            string colorName = item?.Tag?.ToString() ?? "Black";
            return new SolidColorBrush((Color)ColorConverter.ConvertFromString(colorName));
        }

        private Brush GetFillBrush()
        {
            var item = cbFillColor.SelectedItem as ComboBoxItem;
            string colorName = item?.Tag?.ToString() ?? "Transparent";
            return new SolidColorBrush((Color)ColorConverter.ConvertFromString(colorName));
        }

        private void UpdateColorControlsFromShape(Shape shape)
        {
            if (shape == null) return;

            _isUpdatingColorControls = true;
            try
            {
                if (shape.Stroke is SolidColorBrush strokeBrush)
                    SelectColorInComboBox(cbStrokeColor, strokeBrush.Color);

                if (shape.Fill is SolidColorBrush fillBrush)
                    SelectColorInComboBox(cbFillColor, fillBrush.Color);
                else
                    SelectColorInComboBox(cbFillColor, Colors.Transparent);
            }
            finally
            {
                _isUpdatingColorControls = false;
            }
        }

        private static void SelectColorInComboBox(ComboBox comboBox, Color color)
        {
            foreach (ComboBoxItem item in comboBox.Items)
            {
                string tag = item.Tag as string;
                if (string.IsNullOrEmpty(tag)) continue;

                var itemColor = (Color)ColorConverter.ConvertFromString(tag);
                if (itemColor == color)
                {
                    comboBox.SelectedItem = item;
                    return;
                }
            }
        }

        private void SetToolMode(Button activeButton, ToolMode mode)
        {
            _toolMode = mode;

            btnSelect.IsEnabled = true;
            btnRectangle.IsEnabled = true;
            btnEllipse.IsEnabled = true;
            btnLine.IsEnabled = true;
            btnPolygon.IsEnabled = true;

            activeButton.IsEnabled = false;

            _isDrawingShape = false;
            _isDraggingShape = false;
            _isPanningView = false;
            _isDrawingPolygon = false;
            drawCanvas.ReleaseMouseCapture();
        }

        private void OnSelectToolClicked(object sender, RoutedEventArgs e) => SetToolMode(btnSelect, ToolMode.Select);
        private void OnRectangleToolClicked(object sender, RoutedEventArgs e) => SetToolMode(btnRectangle, ToolMode.Rectangle);
        private void OnEllipseToolClicked(object sender, RoutedEventArgs e) => SetToolMode(btnEllipse, ToolMode.Ellipse);
        private void OnLineToolClicked(object sender, RoutedEventArgs e) => SetToolMode(btnLine, ToolMode.Line);
        private void OnPolygonToolClicked(object sender, RoutedEventArgs e) => SetToolMode(btnPolygon, ToolMode.Polygon);

        
// Обработчики мыши вешаем на viewHost (Preview*), чтобы можно было рисовать и взаимодействовать
// даже в "пустой" области вокруг масштабированного/центрированного холста.
private void OnViewHostPreviewLeftDown(object sender, MouseButtonEventArgs e)
{
    OnCanvasLeftDown(sender, e);
}

private void OnViewHostPreviewMouseMove(object sender, MouseEventArgs e)
{
    OnCanvasMouseMove(sender, e);
}

private void OnViewHostPreviewLeftUp(object sender, MouseButtonEventArgs e)
{
    OnCanvasLeftUp(sender, e);
}

private void OnViewHostPreviewRightDown(object sender, MouseButtonEventArgs e)
{
    OnCanvasRightDown(sender, e);
}

private void OnViewHostPreviewRightUp(object sender, MouseButtonEventArgs e)
{
    OnCanvasRightUp(sender, e);
}

private void OnViewHostPreviewMouseWheel(object sender, MouseWheelEventArgs e)
{
    OnCanvasMouseWheel(sender, e);
}

private void OnCanvasLeftDown(object sender, MouseButtonEventArgs e)
        {
            Point position = e.GetPosition(drawCanvas);
			// Не даём начинать рисование за пределами холста.
			// (Пан/зум остаются доступными через правую кнопку и Ctrl+колесо.)
			if (_toolMode != ToolMode.Polygon && _toolMode != ToolMode.Select && !IsPointInsideCanvas(position))
				return;

			// Для многоугольника — если кликнули чуть за границей, просто "прилипнем" к краю.
			if (_toolMode == ToolMode.Polygon)
				position = ClampPointToCanvas(position);

            if (_toolMode == ToolMode.Select)
            {
                SelectShapeAt(position);
                return;
            }

            if (_toolMode == ToolMode.Polygon)
            {
                AddPolygonPoint(position);
                return;
            }

            _undoManager.SaveState(drawCanvas);

            _isDrawingShape = true;
            _drawStartPoint = position;

            switch (_toolMode)
            {
                case ToolMode.Rectangle:
                    _drawingShape = new Rectangle
                    {
                        Stroke = GetStrokeBrush(),
                        Fill = GetFillBrush(),
                        StrokeThickness = 2
                    };
                    break;

                case ToolMode.Ellipse:
                    _drawingShape = new Ellipse
                    {
                        Stroke = GetStrokeBrush(),
                        Fill = GetFillBrush(),
                        StrokeThickness = 2
                    };
                    break;

                case ToolMode.Line:
                    _drawingShape = new Line
                    {
                        Stroke = GetStrokeBrush(),
                        StrokeThickness = 2,
                        X1 = position.X,
                        Y1 = position.Y,
                        X2 = position.X,
                        Y2 = position.Y
                    };
                    break;
            }

            if (_drawingShape != null)
            {
                drawCanvas.Children.Add(_drawingShape);
                drawCanvas.CaptureMouse();

                _selectedShape = _drawingShape;
                UpdateColorControlsFromShape(_selectedShape);
            }
        }

        private void OnCanvasMouseMove(object sender, MouseEventArgs e)
        {
            if (_isPanningView)
            {
                PanView(e);
                return;
            }

            if (_toolMode == ToolMode.Select &&
                _isDraggingShape &&
                _selectedShape != null &&
                e.LeftButton == MouseButtonState.Pressed)
            {
                DragSelectedShapeTo(e.GetPosition(drawCanvas));
                return;
            }

            if (_isDrawingShape && _drawingShape != null)
            {
				Point position = ClampPointToCanvas(e.GetPosition(drawCanvas));

                if (_drawingShape is Rectangle || _drawingShape is Ellipse)
                {
                    double x = Math.Min(position.X, _drawStartPoint.X);
                    double y = Math.Min(position.Y, _drawStartPoint.Y);
                    double width = Math.Abs(position.X - _drawStartPoint.X);
                    double height = Math.Abs(position.Y - _drawStartPoint.Y);

                    Canvas.SetLeft(_drawingShape, x);
                    Canvas.SetTop(_drawingShape, y);
                    _drawingShape.Width = width;
                    _drawingShape.Height = height;
                }
                else if (_drawingShape is Line line)
                {
                    line.X2 = position.X;
                    line.Y2 = position.Y;
                }
            }
        }

        private void OnCanvasLeftUp(object sender, MouseButtonEventArgs e)
        {
            _isDrawingShape = false;
            _isDraggingShape = false;
            drawCanvas.ReleaseMouseCapture();
        }

        private void AddPolygonPoint(Point position)
        {
			position = ClampPointToCanvas(position);
            if (!_isDrawingPolygon)
            {
                _undoManager.SaveState(drawCanvas);

                _isDrawingPolygon = true;
                _polygonPoints.Clear();

                _drawingPolygon = new Polygon
                {
                    Stroke = GetStrokeBrush(),
                    Fill = GetFillBrush(),
                    StrokeThickness = 2
                };
                drawCanvas.Children.Add(_drawingPolygon);
            }

            _polygonPoints.Add(position);
            _drawingPolygon.Points = new PointCollection(_polygonPoints);

            drawCanvas.CaptureMouse();
            _selectedShape = _drawingPolygon;
            UpdateColorControlsFromShape(_selectedShape);
        }

        private void CompletePolygon()
        {
            _isDrawingPolygon = false;

            if (_drawingPolygon != null)
            {
                _selectedShape = _drawingPolygon;
                UpdateColorControlsFromShape(_selectedShape);
            }

            _drawingPolygon = null;
            _polygonPoints.Clear();
            drawCanvas.ReleaseMouseCapture();
        }

        private void SelectShapeAt(Point pos)
        {
            _selectedShape = null;
            _isDraggingShape = false;

            HitTestResult hit = VisualTreeHelper.HitTest(drawCanvas, pos);

            if (hit?.VisualHit is Shape shape)
            {
                _selectedShape = shape;
                _isDraggingShape = true;
                _dragStartPoint = pos;

                // Сохраняем состояние для Undo
                _undoManager.SaveState(drawCanvas);

                // Запоминаем стартовые координаты для перемещения
                if (shape is Line l)
                {
                    _dragLineX1 = l.X1;
                    _dragLineY1 = l.Y1;
                    _dragLineX2 = l.X2;
                    _dragLineY2 = l.Y2;
                }
                else if (shape is Polygon pg)
                {
                    _dragPolygonPoints = new List<Point>(pg.Points);
                }
                else
                {
                    _dragStartLeft = Canvas.GetLeft(shape);
                    _dragStartTop = Canvas.GetTop(shape);
                }

                drawCanvas.CaptureMouse();
                UpdateColorControlsFromShape(shape);
            }
        }

        private void DragSelectedShapeTo(Point pos)
        {
            // Насколько сместилась мышь от точки начала перетаскивания
            double dx = pos.X - _dragStartPoint.X;
            double dy = pos.Y - _dragStartPoint.Y;

			// Ограничиваем перемещение так, чтобы фигура не выходила за пределы логического холста
			double cw = CanvasLogicalWidth;
			double ch = CanvasLogicalHeight;

            if (_selectedShape is Line l)
            {
				double minX = Math.Min(_dragLineX1, _dragLineX2);
				double maxX = Math.Max(_dragLineX1, _dragLineX2);
				double minY = Math.Min(_dragLineY1, _dragLineY2);
				double maxY = Math.Max(_dragLineY1, _dragLineY2);

				dx = Clamp(dx, -minX, cw - maxX);
				dy = Clamp(dy, -minY, ch - maxY);

				l.X1 = _dragLineX1 + dx;
				l.Y1 = _dragLineY1 + dy;
				l.X2 = _dragLineX2 + dx;
				l.Y2 = _dragLineY2 + dy;
            }
            else if (_selectedShape is Polygon pg && _dragPolygonPoints != null)
            {
				double minX = double.PositiveInfinity;
				double maxX = double.NegativeInfinity;
				double minY = double.PositiveInfinity;
				double maxY = double.NegativeInfinity;
				foreach (var p in _dragPolygonPoints)
				{
					minX = Math.Min(minX, p.X);
					maxX = Math.Max(maxX, p.X);
					minY = Math.Min(minY, p.Y);
					maxY = Math.Max(maxY, p.Y);
				}

				dx = Clamp(dx, -minX, cw - maxX);
				dy = Clamp(dy, -minY, ch - maxY);

                var newPoints = new PointCollection();
                for (int i = 0; i < pg.Points.Count; i++)
                {
                    var p = _dragPolygonPoints[i];
                    newPoints.Add(new Point(p.X + dx, p.Y + dy));
                }
                pg.Points = newPoints;
            }
            else
            {
				double left = _dragStartLeft + dx;
				double top = _dragStartTop + dy;
				if (double.IsNaN(left)) left = 0;
				if (double.IsNaN(top)) top = 0;

				double w = _selectedShape.Width;
				double h = _selectedShape.Height;
				if (double.IsNaN(w) || w <= 0) w = 0;
				if (double.IsNaN(h) || h <= 0) h = 0;

				left = Clamp(left, 0, Math.Max(0, cw - w));
				top = Clamp(top, 0, Math.Max(0, ch - h));

				Canvas.SetLeft(_selectedShape, left);
				Canvas.SetTop(_selectedShape, top);
            }
        }

        private void OnCanvasRightDown(object sender, MouseButtonEventArgs e)
        {
            if (_toolMode == ToolMode.Polygon && _isDrawingPolygon)
            {
                CompletePolygon();
                return;
            }

            _isPanningView = true;
            _panStartViewPoint = e.GetPosition(viewHost);
            _panStartTranslateX = canvasTranslateTransform.X;
            _panStartTranslateY = canvasTranslateTransform.Y;

            drawCanvas.CaptureMouse();
        }

        private void OnCanvasRightUp(object sender, MouseButtonEventArgs e)
        {
            _isPanningView = false;
            drawCanvas.ReleaseMouseCapture();
        }

        private void PanView(MouseEventArgs e)
        {
            Point current = e.GetPosition(viewHost);
            double dx = current.X - _panStartViewPoint.X;
            double dy = current.Y - _panStartViewPoint.Y;

            canvasTranslateTransform.X = _panStartTranslateX + dx;
            canvasTranslateTransform.Y = _panStartTranslateY + dy;

            ClampPanTranslation();
        }

        private void OnStrokeColorSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isUpdatingColorControls)
                return;

            if (_selectedShape != null)
            {
                _undoManager.SaveState(drawCanvas);
                _selectedShape.Stroke = GetStrokeBrush();
            }
        }

        private void OnFillColorSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isUpdatingColorControls)
                return;

            if (_selectedShape != null)
            {
                _undoManager.SaveState(drawCanvas);
                _selectedShape.Fill = GetFillBrush();
            }
        }

        private void OnIncreaseSizeClicked(object sender, RoutedEventArgs e)
        {
            ScaleSelectedShapeByFactor(1.1);
        }

        private void OnDecreaseSizeClicked(object sender, RoutedEventArgs e)
        {
            ScaleSelectedShapeByFactor(0.9);
        }

        private void ScaleSelectedShapeByFactor(double factor)
        {
            if (_selectedShape == null)
                return;

            _undoManager.SaveState(drawCanvas);

            if (_selectedShape is Line line)
            {
                double cx = (line.X1 + line.X2) / 2.0;
                double cy = (line.Y1 + line.Y2) / 2.0;

				if (factor > 1.0)
				{
					double maxAbsX = Math.Max(Math.Abs(line.X1 - cx), Math.Abs(line.X2 - cx));
					double maxAbsY = Math.Max(Math.Abs(line.Y1 - cy), Math.Abs(line.Y2 - cy));

					double maxFactorX = double.PositiveInfinity;
					if (maxAbsX > 0)
						maxFactorX = Math.Min(cx / maxAbsX, (CanvasLogicalWidth - cx) / maxAbsX);
					double maxFactorY = double.PositiveInfinity;
					if (maxAbsY > 0)
						maxFactorY = Math.Min(cy / maxAbsY, (CanvasLogicalHeight - cy) / maxAbsY);

					double maxFactor = Math.Min(maxFactorX, maxFactorY);
					if (!double.IsInfinity(maxFactor))
						factor = Math.Min(factor, maxFactor);
				}

                line.X1 = cx + (line.X1 - cx) * factor;
                line.Y1 = cy + (line.Y1 - cy) * factor;
                line.X2 = cx + (line.X2 - cx) * factor;
                line.Y2 = cy + (line.Y2 - cy) * factor;
                return;
            }

            if (_selectedShape is Polygon polygon)
            {
                if (polygon.Points.Count == 0) return;

                double sumX = 0, sumY = 0;
                foreach (var p in polygon.Points)
                {
                    sumX += p.X;
                    sumY += p.Y;
                }

                double centerX = sumX / polygon.Points.Count;
                double centerY = sumY / polygon.Points.Count;

				if (factor > 1.0)
				{
					double maxFactor = double.PositiveInfinity;
					foreach (var p in polygon.Points)
					{
						double dx = p.X - centerX;
						if (dx > 0)
							maxFactor = Math.Min(maxFactor, (CanvasLogicalWidth - centerX) / dx);
						else if (dx < 0)
							maxFactor = Math.Min(maxFactor, centerX / (-dx));

						double dy = p.Y - centerY;
						if (dy > 0)
							maxFactor = Math.Min(maxFactor, (CanvasLogicalHeight - centerY) / dy);
						else if (dy < 0)
							maxFactor = Math.Min(maxFactor, centerY / (-dy));
					}

					if (!double.IsInfinity(maxFactor))
						factor = Math.Min(factor, maxFactor);
				}

                var newPoints = new PointCollection();
                foreach (var p in polygon.Points)
                {
                    newPoints.Add(new Point(
                        centerX + (p.X - centerX) * factor,
                        centerY + (p.Y - centerY) * factor));
                }
                polygon.Points = newPoints;
                return;
            }

            double left = Canvas.GetLeft(_selectedShape);
            double top = Canvas.GetTop(_selectedShape);

            if (double.IsNaN(left)) left = 0;
            if (double.IsNaN(top)) top = 0;

            double width = _selectedShape.Width;
            double height = _selectedShape.Height;

            if (width <= 0 || height <= 0)
                return;

            double centerXShape = left + width / 2.0;
            double centerYShape = top + height / 2.0;

            double newWidth = width * factor;
            double newHeight = height * factor;

			// Не даём разрастись больше размеров холста
			if (factor > 1.0)
			{
				double maxFactorBySize = Math.Min(CanvasLogicalWidth / width, CanvasLogicalHeight / height);
				factor = Math.Min(factor, maxFactorBySize);
				newWidth = width * factor;
				newHeight = height * factor;
			}

            if (newWidth < 5 || newHeight < 5)
                return;

            double newLeft = centerXShape - newWidth / 2.0;
            double newTop = centerYShape - newHeight / 2.0;

			// Сдвиг, если изменения размера вылезли за границы
			newLeft = Clamp(newLeft, 0, Math.Max(0, CanvasLogicalWidth - newWidth));
			newTop = Clamp(newTop, 0, Math.Max(0, CanvasLogicalHeight - newHeight));

            _selectedShape.Width = newWidth;
            _selectedShape.Height = newHeight;
            Canvas.SetLeft(_selectedShape, newLeft);
            Canvas.SetTop(_selectedShape, newTop);
        }

        private void OnDeleteClicked(object sender, RoutedEventArgs e)
        {
            if (_selectedShape != null)
            {
                _undoManager.SaveState(drawCanvas);
                drawCanvas.Children.Remove(_selectedShape);
                _selectedShape = null;
            }
        }

        private void OnUndoClicked(object sender, RoutedEventArgs e)
        {
            _undoManager.Undo(drawCanvas);
            _selectedShape = null;
        }

        private void OnCanvasMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (!Keyboard.IsKeyDown(Key.LeftCtrl) && !Keyboard.IsKeyDown(Key.RightCtrl))
                return;

			EnsureCanvasSize();

            double viewWidth = viewHost.ActualWidth;
            double viewHeight = viewHost.ActualHeight;
            if (viewWidth <= 0 || viewHeight <= 0) return;

			double fitZoom = Math.Min(viewWidth / CanvasLogicalWidth, viewHeight / CanvasLogicalHeight);
			double minZoom = fitZoom;

			double oldZoom = _zoomFactor;
			double newZoom = oldZoom + (e.Delta > 0 ? ZoomStep : -ZoomStep);
			newZoom = Clamp(newZoom, minZoom, MaxZoomFactor);
			if (Math.Abs(newZoom - oldZoom) < 0.0001)
			{
				e.Handled = true;
				return;
			}

			// Зумим относительно курсора мыши 
			Point mouse = e.GetPosition(viewHost);
			double logicalX = (mouse.X - canvasTranslateTransform.X) / oldZoom;
			double logicalY = (mouse.Y - canvasTranslateTransform.Y) / oldZoom;

			_zoomFactor = newZoom;
			canvasScaleTransform.ScaleX = _zoomFactor;
			canvasScaleTransform.ScaleY = _zoomFactor;

			canvasTranslateTransform.X = mouse.X - logicalX * _zoomFactor;
			canvasTranslateTransform.Y = mouse.Y - logicalY * _zoomFactor;

			ClampPanTranslation();
            e.Handled = true;
        }

        private void ApplyZoomToView()
        {
			EnsureCanvasSize();

            double viewWidth = viewHost.ActualWidth;
            double viewHeight = viewHost.ActualHeight;
            if (viewWidth <= 0 || viewHeight <= 0)
                return;

            double fitZoom = Math.Min(viewWidth / CanvasLogicalWidth, viewHeight / CanvasLogicalHeight);
            double minZoom = fitZoom;
            _zoomFactor = Clamp(_zoomFactor, minZoom, MaxZoomFactor);

            canvasScaleTransform.ScaleX = _zoomFactor;
            canvasScaleTransform.ScaleY = _zoomFactor;

            ClampPanTranslation();
        }

        private void ClampPanTranslation()
        {
            double viewWidth = viewHost.ActualWidth;
            double viewHeight = viewHost.ActualHeight;
            if (viewWidth <= 0 || viewHeight <= 0)
                return;

            double contentWidth = CanvasLogicalWidth * _zoomFactor;
            double contentHeight = CanvasLogicalHeight * _zoomFactor;

            if (contentWidth <= viewWidth)
            {
                canvasTranslateTransform.X = (viewWidth - contentWidth) / 2.0;
            }
            else
            {
                double minX = viewWidth - contentWidth;
                double maxX = 0;
                canvasTranslateTransform.X = Clamp(canvasTranslateTransform.X, minX, maxX);
            }

            if (contentHeight <= viewHeight)
            {
                canvasTranslateTransform.Y = (viewHeight - contentHeight) / 2.0;
            }
            else
            {
                double minY = viewHeight - contentHeight;
                double maxY = 0;
                canvasTranslateTransform.Y = Clamp(canvasTranslateTransform.Y, minY, maxY);
            }
        }

        private void OnSaveProjectClicked(object sender, RoutedEventArgs e)
        {
            var dialog = new SaveFileDialog
            {
                Title = "Сохранить проект",
                Filter = "Проект редактора (*.geproj)|*.geproj|Все файлы (*.*)|*.*",
                DefaultExt = "geproj"
            };

            if (dialog.ShowDialog() == true)
            {
                try
                {
                    ProjectStorage.Save(drawCanvas, dialog.FileName);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Ошибка при сохранении проекта:\n" + ex.Message);
                }
            }
        }

        private void OnLoadProjectClicked(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Title = "Загрузить проект",
                Filter = "Проект редактора (*.geproj)|*.geproj|Все файлы (*.*)|*.*",
                DefaultExt = "geproj"
            };

            if (dialog.ShowDialog() == true)
            {
                try
                {
                    ProjectStorage.Load(drawCanvas, dialog.FileName);

                    _selectedShape = null;
                    _undoManager.Clear();
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Ошибка при загрузке проекта:\n" + ex.Message);
                }
            }
        }
    }
}
