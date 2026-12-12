using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace HearthstoneHungary.Core
{
    /// <summary>Egy pont a vonaldiagramon: a vízszintes hely sorszáma, az érték és a szöveg, ami az egér alatt megjelenik.</summary>
    public sealed class ChartPoint
    {
        public int Slot { get; set; }

        public double Value { get; set; }

        public string Tip { get; set; }
    }

    /// <summary>Egy vonal a diagramon (pl. egy formátum rangja).</summary>
    public sealed class ChartSeries
    {
        public string Name { get; set; }

        public Brush Brush { get; set; }

        public List<ChartPoint> Points { get; } = new List<ChartPoint>();
    }

    /// <summary>Egy vízszintes segédvonal a feliratával.</summary>
    public sealed class ChartTick
    {
        public double Value { get; set; }

        public string Label { get; set; }
    }

    /// <summary>A vonaldiagram adatai: a vonalak, a függőleges tengely és a vízszintes tengely feliratai (lásd GameStats).</summary>
    public sealed class ChartData
    {
        public List<ChartSeries> Series { get; } = new List<ChartSeries>();

        public List<ChartTick> Ticks { get; } = new List<ChartTick>();

        /// <summary>A függőleges tengely alja és teteje.</summary>
        public double Min { get; set; }

        public double Max { get; set; }

        /// <summary>A vízszintes helyek száma (a pontok Slot értéke 0-tól Slots - 1-ig mehet).</summary>
        public int Slots { get; set; }

        /// <summary>A vízszintes tengely két vége (pl. az első és az utolsó meccs napja) és a középre írt szöveg.</summary>
        public string FromLabel { get; set; }

        public string ToLabel { get; set; }

        public string Caption { get; set; }
    }

    /// <summary>
    /// Egyszerű vonaldiagram a Statisztika fülre (a rang, illetve a Battlegrounds rating alakulása meccsről meccsre).
    /// A színeket a téma erőforrásaiból kapja (DynamicResource), így a világos / sötét váltást magától követi.
    /// Az egér alatt a legközelebbi pont kiemelve látszik a szövegével.
    /// </summary>
    public sealed class LineChart : FrameworkElement
    {
        public static readonly DependencyProperty TextBrushProperty = BrushProperty(nameof(TextBrush));
        public static readonly DependencyProperty StrongBrushProperty = BrushProperty(nameof(StrongBrush));
        public static readonly DependencyProperty GridBrushProperty = BrushProperty(nameof(GridBrush));
        public static readonly DependencyProperty BoxBrushProperty = BrushProperty(nameof(BoxBrush));
        public static readonly DependencyProperty BoxBorderBrushProperty = BrushProperty(nameof(BoxBorderBrush));

        private static readonly Typeface NormalFace = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        private static readonly Typeface StrongFace = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

        /// <summary>Ennyi pontig minden pont kis körrel is látszik; e fölött csak a vonal és az utolsó pont.</summary>
        private const int MaxDots = 40;

        private ChartData _data;
        private ChartSeries _hoverSeries;
        private ChartPoint _hover;
        private Rect _plot;

        /// <summary>A feliratok színe (tengely, jelmagyarázat).</summary>
        public Brush TextBrush
        {
            get => (Brush)GetValue(TextBrushProperty);
            set => SetValue(TextBrushProperty, value);
        }

        /// <summary>A kiemelt pont szövegének színe.</summary>
        public Brush StrongBrush
        {
            get => (Brush)GetValue(StrongBrushProperty);
            set => SetValue(StrongBrushProperty, value);
        }

        /// <summary>A vízszintes segédvonalak színe.</summary>
        public Brush GridBrush
        {
            get => (Brush)GetValue(GridBrushProperty);
            set => SetValue(GridBrushProperty, value);
        }

        /// <summary>A kiemelt pont szövegdobozának háttere és kerete.</summary>
        public Brush BoxBrush
        {
            get => (Brush)GetValue(BoxBrushProperty);
            set => SetValue(BoxBrushProperty, value);
        }

        public Brush BoxBorderBrush
        {
            get => (Brush)GetValue(BoxBorderBrushProperty);
            set => SetValue(BoxBorderBrushProperty, value);
        }

        public ChartData Data
        {
            get => _data;
            set
            {
                _data = value;
                _hover = null;
                _hoverSeries = null;
                InvalidateVisual();
            }
        }

        /// <summary>Előnézet (lásd PreviewRenderer): az első vonal adott arányánál lévő pont kiemelése, mintha ott állna az egér.</summary>
        internal void PreviewHover(double fraction)
        {
            var series = _data?.Series.FirstOrDefault(s => s.Points.Count > 0);
            if (series == null)
                return;
            _hoverSeries = series;
            _hover = series.Points[Math.Max(0, Math.Min(series.Points.Count - 1, (int)Math.Round(fraction * (series.Points.Count - 1))))];
            InvalidateVisual();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_data == null || _plot.Width <= 0)
                return;
            var mouse = e.GetPosition(this);
            ChartSeries bestSeries = null;
            ChartPoint best = null;
            double bestX = double.MaxValue, bestY = double.MaxValue;
            foreach (var series in _data.Series)
            {
                foreach (var point in series.Points)
                {
                    var dx = Math.Abs(X(point.Slot) - mouse.X);
                    var dy = Math.Abs(Y(point.Value) - mouse.Y);
                    if (dx < bestX - 0.5 || (dx < bestX + 0.5 && dy < bestY))
                    {
                        bestX = dx;
                        bestY = dy;
                        best = point;
                        bestSeries = series;
                    }
                }
            }
            if (!ReferenceEquals(best, _hover))
            {
                _hover = best;
                _hoverSeries = bestSeries;
                InvalidateVisual();
            }
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hover == null)
                return;
            _hover = null;
            _hoverSeries = null;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            var width = ActualWidth;
            var height = ActualHeight;
            // Átlátszó háttér, hogy az egér a vonalak között is a diagramé legyen.
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, width, height));
            _plot = Rect.Empty;
            var data = _data;
            if (data == null || data.Series.Count == 0 || width < 120 || height < 80)
                return;

            var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            var textBrush = TextBrush ?? Brushes.Gray;
            var gridBrush = GridBrush ?? Brushes.LightGray;
            var boxBrush = BoxBrush ?? Brushes.White;

            var labels = data.Ticks.Select(t => Text(t.Label, 10.5, textBrush, NormalFace, dpi)).ToList();
            var axisWidth = labels.Count > 0 ? Math.Ceiling(labels.Max(l => l.Width)) + 8 : 0;
            var legend = data.Series.Count > 1;
            var top = legend ? 24.0 : 8.0;
            var bottom = height - 22;
            var right = width - 12;
            _plot = new Rect(axisWidth, top, Math.Max(1, right - axisWidth), Math.Max(1, bottom - top));

            // Segédvonalak a feliratukkal
            var gridPen = new Pen(gridBrush, 1);
            gridPen.Freeze();
            for (var i = 0; i < data.Ticks.Count; i++)
            {
                var y = Math.Round(Y(data.Ticks[i].Value)) + 0.5;
                dc.DrawLine(gridPen, new Point(_plot.Left, y), new Point(_plot.Right, y));
                dc.DrawText(labels[i], new Point(axisWidth - 8 - labels[i].Width, y - labels[i].Height / 2));
            }

            // Vízszintes tengely: a két vége és középen a meccsek száma
            DrawBottomText(dc, data.FromLabel, textBrush, dpi, bottom, 0);
            DrawBottomText(dc, data.ToLabel, textBrush, dpi, bottom, 1);
            DrawBottomText(dc, data.Caption, textBrush, dpi, bottom, 0.5);

            // Jelmagyarázat, ha több vonal van
            if (legend)
            {
                var x = _plot.Left;
                foreach (var series in data.Series)
                {
                    var name = Text(series.Name, 11, textBrush, NormalFace, dpi);
                    dc.DrawEllipse(series.Brush, null, new Point(x + 4, 9), 4, 4);
                    dc.DrawText(name, new Point(x + 13, 9 - name.Height / 2));
                    x += 13 + name.Width + 14;
                }
            }

            var total = data.Series.Sum(s => s.Points.Count);
            foreach (var series in data.Series)
            {
                if (series.Points.Count == 0)
                    continue;
                var points = series.Points.Select(p => new Point(X(p.Slot), Y(p.Value))).ToList();
                if (points.Count > 1)
                {
                    // Egyetlen vonalnál halvány kitöltés a vonal alatt
                    if (data.Series.Count == 1 && series.Brush is SolidColorBrush solid)
                    {
                        var fill = new SolidColorBrush(solid.Color) { Opacity = 0.12 };
                        fill.Freeze();
                        var area = new StreamGeometry();
                        using (var context = area.Open())
                        {
                            context.BeginFigure(new Point(points[0].X, _plot.Bottom), true, true);
                            context.PolyLineTo(points, false, false);
                            context.LineTo(new Point(points[points.Count - 1].X, _plot.Bottom), false, false);
                        }
                        area.Freeze();
                        dc.DrawGeometry(fill, null, area);
                    }
                    var pen = new Pen(series.Brush, 2) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                    pen.Freeze();
                    var line = new StreamGeometry();
                    using (var context = line.Open())
                    {
                        context.BeginFigure(points[0], false, false);
                        context.PolyLineTo(points.Skip(1).ToList(), true, true);
                    }
                    line.Freeze();
                    dc.DrawGeometry(null, pen, line);
                }
                if (total <= MaxDots)
                {
                    foreach (var point in points)
                        dc.DrawEllipse(series.Brush, null, point, 2.5, 2.5);
                }
                // Az utolsó pont (a mostani érték) kiemelve
                var ring = new Pen(boxBrush, 1.5);
                ring.Freeze();
                dc.DrawEllipse(series.Brush, ring, points[points.Count - 1], 4, 4);
            }

            if (_hover != null && _hoverSeries != null)
                DrawHover(dc, gridBrush, boxBrush, dpi, width);
        }

        private void DrawHover(DrawingContext dc, Brush gridBrush, Brush boxBrush, double dpi, double width)
        {
            var point = new Point(X(_hover.Slot), Y(_hover.Value));
            var guide = new Pen(gridBrush, 1);
            guide.Freeze();
            var guideX = Math.Round(point.X) + 0.5;
            dc.DrawLine(guide, new Point(guideX, _plot.Top), new Point(guideX, _plot.Bottom));
            var marker = new Pen(_hoverSeries.Brush, 2);
            marker.Freeze();
            dc.DrawEllipse(boxBrush, marker, point, 5, 5);

            if (string.IsNullOrEmpty(_hover.Tip))
                return;
            var text = Text(_hover.Tip, 11.5, StrongBrush ?? Brushes.Black, StrongFace, dpi);
            text.MaxTextWidth = Math.Max(40, width - 18);
            text.MaxLineCount = 1;
            text.Trimming = TextTrimming.CharacterEllipsis;
            var boxWidth = Math.Ceiling(text.Width) + 16;
            var boxHeight = Math.Ceiling(text.Height) + 8;
            var left = Math.Max(0, Math.Min(width - boxWidth, point.X - boxWidth / 2));
            // A pont fölé, ha ott nincs hely, alá
            var topEdge = point.Y - boxHeight - 10;
            if (topEdge < 0)
                topEdge = point.Y + 10;
            var border = new Pen(BoxBorderBrush ?? gridBrush, 1);
            border.Freeze();
            dc.DrawRoundedRectangle(boxBrush, border, new Rect(Math.Round(left) + 0.5, Math.Round(topEdge) + 0.5, boxWidth, boxHeight), 4, 4);
            dc.DrawText(text, new Point(Math.Round(left) + 8.5, Math.Round(topEdge) + 4.5));
        }

        /// <param name="align">0: a diagram bal széléhez, 0.5: középre, 1: a jobb széléhez igazítva.</param>
        private void DrawBottomText(DrawingContext dc, string value, Brush brush, double dpi, double bottom, double align)
        {
            if (string.IsNullOrEmpty(value))
                return;
            var text = Text(value, 10.5, brush, NormalFace, dpi);
            dc.DrawText(text, new Point(_plot.Left + (_plot.Width - text.Width) * align, bottom + 6));
        }

        private double X(int slot)
        {
            var slots = _data?.Slots ?? 0;
            return slots <= 1 ? _plot.Left + _plot.Width / 2 : _plot.Left + _plot.Width * slot / (slots - 1);
        }

        private double Y(double value)
        {
            var span = _data.Max - _data.Min;
            return span <= 0 ? _plot.Top + _plot.Height / 2 : _plot.Bottom - (value - _data.Min) / span * _plot.Height;
        }

        private static FormattedText Text(string value, double size, Brush brush, Typeface face, double dpi) =>
            new FormattedText(value ?? "", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face, size, brush, dpi);

        private static DependencyProperty BrushProperty(string name) =>
            DependencyProperty.Register(name, typeof(Brush), typeof(LineChart), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    }
}
