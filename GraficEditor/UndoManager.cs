using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Shapes;

namespace GraficEditor
{
    public class UndoManager
    {
        private readonly int _maxSteps;
        private readonly List<List<UIElement>> _states = new List<List<UIElement>>();

        public UndoManager(int maxSteps = 5)
        {
            _maxSteps = maxSteps;
        }

        public void SaveState(Canvas canvas)
        {
            var snapshot = new List<UIElement>();

            foreach (UIElement child in canvas.Children)
            {
                if (child is Shape shape)
                {
                    Shape copy = ShapeHelper.CloneShape(shape);
                    snapshot.Add(copy);
                }
            }

            if (_states.Count == _maxSteps)
                _states.RemoveAt(0);

            _states.Add(snapshot);
        }

        public bool CanUndo => _states.Count > 0;

        public void Undo(Canvas canvas)
        {
            if (!CanUndo)
                return;

            var snapshot = _states[_states.Count - 1];
            _states.RemoveAt(_states.Count - 1);

            canvas.Children.Clear();
            foreach (var element in snapshot)
                canvas.Children.Add(element);
        }

        public void Clear()
        {
            _states.Clear();
        }
    }
}

