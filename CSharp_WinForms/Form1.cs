using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.IO.Ports;
using System.Text;
using System.Windows.Forms;

namespace SensorMonitor2
{
    public partial class Form1 : Form
    {
        private const int MaxPoints = 50;       // 50 точек × 2 с ≈ 100 с наблюдения

        // геометрия области графика (пиксели)
        private const int PlotLeft = 48;
        private const int PlotRight = 54;
        private const int PlotTop = 34;
        private const int PlotBottom = 34;

        private SerialPort port;
        private readonly List<double> tempValues = new List<double>();
        private readonly List<double> humValues = new List<double>();
        private readonly List<DateTime> timeValues = new List<DateTime>();
        private bool closing;
        private int hoverIndex = -1;            // точка под курсором, -1 — курсора нет

        public Form1()
        {
            InitializeComponent();

            // Загружаем COM-порты
            cmbPorts.Items.AddRange(SerialPort.GetPortNames());
            if (cmbPorts.Items.Count > 0)
                cmbPorts.SelectedIndex = 0;

            // Включаем двойную буферизацию для picGraph
            typeof(PictureBox)
                .GetProperty("DoubleBuffered",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(picGraph, true);

            SetState(false);
            lblTemp.Text = "T = -- °C";
            lblHum.Text = "H = -- %";
            lblLast.Text = "Последний пакет: --";

            picGraph.Resize += (s, e) => DrawGraph();
            picGraph.MouseMove += PicGraph_MouseMove;
            picGraph.MouseLeave += (s, e) => SetHover(-1);
        }

        // ---------------------------------------------------------------- связь

        private void btnStart_Click(object sender, EventArgs e)
        {
            if (port != null && port.IsOpen)
            {
                Disconnect();
                return;
            }

            if (cmbPorts.SelectedItem == null)
            {
                MessageBox.Show(this, "Выберите COM-порт.", "Подключение",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            try
            {
                port = new SerialPort(cmbPorts.SelectedItem.ToString(),
                                      9600, Parity.None, 8, StopBits.One);
                port.ReadTimeout = 1000;
                port.Handshake = Handshake.None;

                port.DataReceived += Port_DataReceived;   // подписка до Open
                port.Open();

                SetState(true);
            }
            catch (UnauthorizedAccessException)
            {
                ShowError("Порт занят другим приложением.");
                DisposePort();
            }
            catch (IOException ex)
            {
                ShowError("Порт недоступен: " + ex.Message);
                DisposePort();
            }
            catch (ArgumentException ex)
            {
                ShowError("Некорректное имя порта: " + ex.Message);
                DisposePort();
            }
        }

        private void Port_DataReceived(object sender, SerialDataReceivedEventArgs e)
        {
            string line;
            try
            {
                line = port.ReadLine().Trim();
            }
            catch (TimeoutException)
            {
                ReportFault("Нет данных от устройства.");
                return;
            }
            catch (IOException)
            {
                ReportFault("Связь потеряна.");
                return;
            }
            catch (InvalidOperationException)
            {
                return;                     // порт закрыт параллельно
            }

            if (line.Length == 0 || line == "ERROR")
                return;

            string[] parts = line.Split(',');
            if (parts.Length != 2)
                return;

            if (!double.TryParse(parts[0], NumberStyles.Float,
                                 CultureInfo.InvariantCulture, out double t) ||
                !double.TryParse(parts[1], NumberStyles.Float,
                                 CultureInfo.InvariantCulture, out double h))
                return;

            // паспортные пределы DHT22
            if (t < -40.0 || t > 80.0 || h < 0.0 || h > 100.0)
                return;

            if (closing || IsDisposed || !IsHandleCreated)
                return;

            Invoke(new Action(() => AddPoint(t, h)));
        }

        private void AddPoint(double t, double h)
        {
            tempValues.Add(t);
            humValues.Add(h);
            timeValues.Add(DateTime.Now);

            if (tempValues.Count > MaxPoints)
            {
                tempValues.RemoveAt(0);
                humValues.RemoveAt(0);
                timeValues.RemoveAt(0);
            }

            lblTemp.Text = t.ToString("F2") + " °C";
            lblHum.Text = h.ToString("F2") + " %";
            lblLast.Text = "Последний пакет: " + timeValues[timeValues.Count - 1].ToString("HH:mm:ss");

            DrawGraph();
        }

        private void ReportFault(string message)
        {
            if (closing || IsDisposed || !IsHandleCreated)
                return;

            try
            {
                BeginInvoke(new Action(() =>
                {
                    DisposePort();
                    SetState(false);
                    lblState.Text = message;
                    lblState.ForeColor = Color.Firebrick;
                }));
            }
            catch (InvalidOperationException) { /* форма уже закрыта */ }
        }

        private void Disconnect()
        {
            DisposePort();
            SetState(false);
        }

        private void DisposePort()
        {
            if (port == null)
                return;

            try
            {
                port.DataReceived -= Port_DataReceived;
                if (port.IsOpen)
                    port.Close();
            }
            catch (IOException) { }
            finally
            {
                port.Dispose();
                port = null;
            }
        }

        private void SetState(bool connected)
        {
            btnStart.Text = connected ? "Отключить" : "Подключить";
            cmbPorts.Enabled = !connected;

            if (connected && port != null)
            {
                lblState.Text = "Подключено: " + port.PortName;
                lblState.ForeColor = Color.ForestGreen;
            }
            else
            {
                lblState.Text = "Не подключено";
                lblState.ForeColor = Color.DimGray;
            }
        }

        private void ShowError(string message)
        {
            MessageBox.Show(this, message, "Ошибка",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            closing = true;
            DisposePort();
            base.OnFormClosing(e);
        }

        // ------------------------------------------------------- данные / экспорт

        private void btnClear_Click(object sender, EventArgs e)
        {
            tempValues.Clear();
            humValues.Clear();
            timeValues.Clear();
            hoverIndex = -1;

            lblTemp.Text = "T = -- °C";
            lblHum.Text = "H = -- %";
            lblLast.Text = "Последний пакет: --";

            DrawGraph();                 // пустая область с подсказкой
        }

        private void btnExport_Click(object sender, EventArgs e)
        {
            if (timeValues.Count == 0)
            {
                MessageBox.Show(this, "Нет данных для экспорта.", "Экспорт данных",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using (var dialog = new SaveFileDialog())
            {
                dialog.Title = "Экспорт данных";
                dialog.Filter = "CSV-файл (*.csv)|*.csv|Все файлы (*.*)|*.*";
                dialog.FileName = "sensor_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + ".csv";

                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;

                try
                {
                    int rows = WriteCsv(dialog.FileName);

                    MessageBox.Show(this,
                        "Сохранено строк: " + rows + Environment.NewLine + dialog.FileName,
                        "Экспорт данных", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (UnauthorizedAccessException ex)
                {
                    ShowError("Нет доступа к файлу: " + ex.Message);
                }
                catch (IOException ex)
                {
                    ShowError("Не удалось сохранить файл: " + ex.Message);
                }
            }
        }

        /// <summary>
        /// Записывает накопленные точки в CSV. Дата и время разнесены по двум
        /// колонкам, чтобы Excel показывал их целиком, а не «########»;
        /// разделитель «;» — для русской локали, числа — в инвариантной культуре.
        /// </summary>
        private int WriteCsv(string path)
        {
            using (var writer = new StreamWriter(path, false, new UTF8Encoding(true)))
            {
                writer.WriteLine("Date;Time;Temperature_C;Humidity_%");

                for (int i = 0; i < timeValues.Count; i++)
                {
                    writer.WriteLine(
                        timeValues[i].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ";" +
                        timeValues[i].ToString("HH:mm:ss", CultureInfo.InvariantCulture) + ";" +
                        tempValues[i].ToString("F2", CultureInfo.InvariantCulture) + ";" +
                        humValues[i].ToString("F2", CultureInfo.InvariantCulture));
                }
            }

            return timeValues.Count;
        }

        // --------------------------------------------------------------- графика

        private void DrawGraph()
        {
            if (picGraph.Width < 80 || picGraph.Height < 80)
                return;

            var bmp = new Bitmap(picGraph.Width, picGraph.Height);

            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.White);

                const int left = PlotLeft, right = PlotRight, top = PlotTop, bottom = PlotBottom;
                int w = bmp.Width - left - right;
                int h = bmp.Height - top - bottom;

                if (w < 40 || h < 40)
                {
                    SwapImage(bmp);
                    return;
                }

                using (var font = new Font("Segoe UI", 7.5f))
                using (var bold = new Font("Segoe UI", 8f, FontStyle.Bold))
                using (var hint = new Font("Segoe UI", 9.5f))
                using (var gridPen = new Pen(Color.Gainsboro, 1))
                using (var axisPen = new Pen(Color.DimGray, 1))
                using (var grayBrush = new SolidBrush(Color.DimGray))
                using (var redBrush = new SolidBrush(Color.Firebrick))
                using (var blueBrush = new SolidBrush(Color.SteelBlue))
                {
                    double tMin, tMax, hMin, hMax;
                    GetRange(tempValues, 2.0, 18.0, 28.0, out tMin, out tMax);
                    GetRange(humValues, 10.0, 35.0, 70.0, out hMin, out hMax);

                    DrawLegend(g, bold, redBrush, blueBrush, left, 12);

                    // горизонтальная сетка и две шкалы: слева °C, справа %
                    for (int i = 0; i <= 5; i++)
                    {
                        int y = top + h * i / 5;
                        g.DrawLine(gridPen, left, y, left + w, y);

                        double tv = tMax - (tMax - tMin) * i / 5.0;
                        string ts = tv.ToString("F1");
                        SizeF tsz = g.MeasureString(ts, font);
                        g.DrawString(ts, font, redBrush, left - 4 - tsz.Width, y - 7);

                        double hv = hMax - (hMax - hMin) * i / 5.0;
                        g.DrawString(hv.ToString("F0"), font, blueBrush, left + w + 6, y - 7);
                    }

                    // вертикальная сетка и подписи времени
                    for (int i = 0; i <= 4; i++)
                    {
                        int x = left + w * i / 4;
                        g.DrawLine(gridPen, x, top, x, top + h);

                        string label = TimeLabel(i, 4);
                        SizeF sz = g.MeasureString(label, font);
                        g.DrawString(label, font, grayBrush, x - sz.Width / 2, top + h + 5);
                    }

                    // оси
                    g.DrawLine(axisPen, left, top, left, top + h);
                    g.DrawLine(axisPen, left + w, top, left + w, top + h);
                    g.DrawLine(axisPen, left, top + h, left + w, top + h);

                    // заголовки осей
                    g.DrawString("°C", font, redBrush, left - 4 - g.MeasureString("°C", font).Width, top - 17);
                    g.DrawString("%", font, blueBrush, left + w + 6, top - 17);
                    g.DrawString("время", font, grayBrush, left + w - 26, top + h + 18);

                    if (tempValues.Count < 2)
                    {
                        var hintRect = new RectangleF(left + 8, top + h / 2 - 22, w - 16, 48);
                        g.DrawString("Нет данных.\nПодключите устройство и дождитесь пакета.",
                            hint, grayBrush, hintRect);
                    }
                    else
                    {
                        PointF[] tempPts = BuildPoints(tempValues, tMin, tMax, left, top, w, h);
                        PointF[] humPts = BuildPoints(humValues, hMin, hMax, left, top, w, h);

                        using (var tempPen = new Pen(Color.Firebrick, 2))
                            g.DrawLines(tempPen, tempPts);

                        using (var humPen = new Pen(Color.SteelBlue, 2))
                            g.DrawLines(humPen, humPts);

                        // значения в последней точке
                        DrawPointLabel(g, bold, redBrush, tempPts[tempPts.Length - 1],
                            tempValues[tempValues.Count - 1].ToString("F1") + " °C", bmp.Width, true);
                        DrawPointLabel(g, bold, blueBrush, humPts[humPts.Length - 1],
                            humValues[humValues.Count - 1].ToString("F1") + " %", bmp.Width, false);

                        DrawHover(g, bold, tempPts, humPts, bmp.Width, bmp.Height, left, top, w, h);
                    }
                }
            }

            SwapImage(bmp);
        }

        // ------------------------------------------------------------ кроссхэйр

        private void PicGraph_MouseMove(object sender, MouseEventArgs e)
        {
            int index = -1;

            if (timeValues.Count >= 2)
            {
                int w = picGraph.Width - PlotLeft - PlotRight;
                if (w > 0 && e.X >= PlotLeft && e.X <= PlotLeft + w)
                {
                    double step = (double)w / (timeValues.Count - 1);
                    index = (int)Math.Round((e.X - PlotLeft) / step);

                    if (index < 0)
                        index = 0;
                    if (index >= timeValues.Count)
                        index = timeValues.Count - 1;
                }
            }

            SetHover(index);
        }

        private void SetHover(int index)
        {
            if (hoverIndex == index)
                return;

            hoverIndex = index;
            DrawGraph();
        }

        private void DrawHover(Graphics g, Font font, PointF[] tempPts, PointF[] humPts,
                               int width, int height, int left, int top, int w, int h)
        {
            if (hoverIndex < 0 || hoverIndex >= tempPts.Length || hoverIndex >= humPts.Length)
                return;

            PointF tp = tempPts[hoverIndex];
            PointF hp = humPts[hoverIndex];

            // вертикаль через выбранную точку
            using (var cross = new Pen(Color.DimGray, 1) { DashStyle = DashStyle.Dash })
                g.DrawLine(cross, tp.X, top, tp.X, top + h);

            // маркеры обеих величин
            using (var redMark = new SolidBrush(Color.Firebrick))
            using (var blueMark = new SolidBrush(Color.SteelBlue))
            {
                g.FillEllipse(Brushes.White, tp.X - 4, tp.Y - 4, 8, 8);
                g.FillEllipse(redMark, tp.X - 3, tp.Y - 3, 6, 6);
                g.FillEllipse(Brushes.White, hp.X - 4, hp.Y - 4, 8, 8);
                g.FillEllipse(blueMark, hp.X - 3, hp.Y - 3, 6, 6);
            }

            string text = timeValues[hoverIndex].ToString("HH:mm:ss") + "  T=" +
                          tempValues[hoverIndex].ToString("F1") + "  H=" +
                          humValues[hoverIndex].ToString("F1");

            SizeF size = g.MeasureString(text, font);
            float bw = size.Width + 12;
            float bh = size.Height + 8;

            float bx = tp.X + 10;
            if (bx + bw > width - 2)
                bx = tp.X - 10 - bw;
            if (bx < 2)
                bx = 2;

            float by = tp.Y - bh - 8;
            if (by < top)
                by = hp.Y + 8;
            if (by + bh > height - 2)
                by = height - 2 - bh;

            using (var fill = new SolidBrush(Color.FromArgb(245, 255, 255, 230)))
            using (var border = new Pen(Color.Gray, 1))
            {
                g.FillRectangle(fill, bx, by, bw, bh);
                g.DrawRectangle(border, bx, by, bw, bh);
            }

            g.DrawString(text, font, Brushes.Black, bx + 6, by + 4);
        }

        private string TimeLabel(int index, int divisions)
        {
            if (timeValues.Count >= 2)
            {
                long t0 = timeValues[0].Ticks;
                long t1 = timeValues[timeValues.Count - 1].Ticks;
                long ticks = t0 + (t1 - t0) * index / divisions;
                return new DateTime(ticks).ToString("HH:mm:ss");
            }

            return (-100 + 100 * index / divisions) + " с";
        }

        private static void DrawLegend(Graphics g, Font font, Brush red, Brush blue, int left, int top)
        {
            using (var pen = new Pen(Color.Firebrick, 2))
            {
                g.DrawLine(pen, left, top + 7, left + 22, top + 7);
                g.DrawString("температура", font, red, left + 26, top);
            }

            using (var pen = new Pen(Color.SteelBlue, 2))
            {
                g.DrawLine(pen, left + 122, top + 7, left + 144, top + 7);
                g.DrawString("влажность", font, blue, left + 148, top);
            }
        }

        private static PointF[] BuildPoints(List<double> data, double min, double max,
                                            int left, int top, int w, int h)
        {
            var points = new PointF[data.Count];
            float dx = data.Count > 1 ? (float)w / (data.Count - 1) : 0;

            for (int i = 0; i < data.Count; i++)
            {
                float x = left + i * dx;
                float y = top + (float)((max - data[i]) / (max - min) * h);
                points[i] = new PointF(x, y);
            }

            return points;
        }

        private static void DrawPointLabel(Graphics g, Font font, Brush brush,
                                           PointF point, string text, int width, bool above)
        {
            g.FillEllipse(brush, point.X - 3, point.Y - 3, 6, 6);

            SizeF size = g.MeasureString(text, font);
            float x = point.X + 6;
            if (x + size.Width > width - 2)
                x = point.X - 6 - size.Width;

            float y = above ? point.Y - size.Height - 4 : point.Y + 4;
            if (y < 0)
                y = point.Y + 4;
            if (y + size.Height > g.VisibleClipBounds.Height)
                y = point.Y - size.Height - 4;

            g.DrawString(text, font, brush, x, y);
        }

        private static void GetRange(List<double> data, double minSpan,
                                     double emptyMin, double emptyMax,
                                     out double min, out double max)
        {
            if (data.Count == 0)
            {
                min = emptyMin;
                max = emptyMax;
                return;
            }

            min = data[0];
            max = data[0];

            for (int i = 1; i < data.Count; i++)
            {
                if (data[i] < min) min = data[i];
                if (data[i] > max) max = data[i];
            }

            double span = Math.Max(max - min, minSpan);
            double center = (min + max) / 2.0;

            min = center - span / 2.0;
            max = center + span / 2.0;
        }

        private void SwapImage(Bitmap bmp)
        {
            var old = picGraph.Image;
            picGraph.Image = bmp;
            if (old != null)
                old.Dispose();
        }
    }
}
