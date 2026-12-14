using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Text;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace task
{
    public partial class Form1 : Form
    {
        private readonly Font FontUiRegular = GoogleFonts.Sans(9.5f, FontStyle.Regular);
        private readonly Font FontUiBold = GoogleFonts.Sans(9.5f, FontStyle.Bold);
        private readonly Font FontHeaderBold = GoogleFonts.Sans(8.5f, FontStyle.Bold);
        private readonly Font FontTitle = GoogleFonts.Sans(12f, FontStyle.Bold);
        private readonly Font FontNumber = GoogleFonts.Mono(9.5f, FontStyle.Regular);
        private readonly Font FontNumberBold = GoogleFonts.Mono(9.5f, FontStyle.Bold);

        private readonly SystemMonitorService _service = new();
        private readonly BindingList<SensorRow> _sensorBinding = new();
        private List<SensorRow> _allSensors = new();

        private readonly HashSet<string> _collapsedGroups = new();
        private readonly Dictionary<string, Queue<float>> _sensorGraphs = new();

        private Panel _topBar = null!;
        private Panel _bottomBar = null!;
        private RoundedContainer _segBox = null!;
        private RoundedContainer _searchBox = null!;
        private RoundedContainer _gridCard = null!;
        private RoundedContainer _bottomGraphCard = null!;
        private ApplePillButton _btnTabSensors = null!, _btnTabPerf = null!, _btnTabProcs = null!;
        private ApplePillButton _btnTheme = null!, _btnAbout = null!, _btnResetMinMax = null!, _btnPause = null!, _btnTogglePanel = null!;
        private Panel _pnlSensorsView = null!;
        private PerformanceView _pnlPerfView = null!;
        private ProcessTreeView? _pnlProcsView = null;
        private SmoothGridView _dgvSensors = null!;
        private TextBox _txtSensorFilter = null!;
        private ScientificChartBox _picSelectedSensorChart = null!;
        private Label _lblSelectedSensorTitle = null!, _lblSelectedSensorStats = null!;
        private Label _statusBarText = null!;

        private System.Windows.Forms.Timer _timer = null!;
        private string _selectedSensorKey = "";
        private int _activeTab = 0;
        private bool _isPaused = false;
        private bool _isBusy = false;
        private bool _isSubPanelCollapsed = false;

        public Form1()
        {
            InitializeComponent();
            BuildSmoothAppleUI();
            ApplyThemeToForm();

            HandleCreated += (s, e) => ThemeManager.ApplyTitleBar(this, ThemeManager.CurrentPalette.IsDark);
            ThemeManager.ThemeChanged += OnGlobalThemeChanged;

            FormClosing += (s, e) =>
            {
                ThemeManager.ThemeChanged -= OnGlobalThemeChanged;
                _timer?.Stop();
                _timer?.Dispose();
                _service?.Dispose();
                _pnlProcsView?.Dispose();
                Icon?.Dispose();
            };

            _timer = new System.Windows.Forms.Timer { Interval = 1000, Enabled = true };
            _timer.Tick += async (s, e) => await PollHardwareAsync();
            _ = PollHardwareAsync();

            Shown += (s, e) =>
            {
                if (!AboutDialog.IsHiddenOnStartup())
                {
                    using var dlg = new AboutDialog(showDontShowCheckbox: true);
                    dlg.ShowDialog(this);
                }
            };
        }

        private void OnGlobalThemeChanged()
        {
            if (IsDisposed) return;
            if (InvokeRequired) { BeginInvoke(ApplyThemeToForm); return; }
            ApplyThemeToForm();
        }

        private void BuildSmoothAppleUI()
        {
            Text = "TASk";
            Icon = AppBrandLogo.CreateWindowIcon(64);
            Size = new Size(1420, 790);
            MinimumSize = new Size(1140, 650);
            Font = FontUiRegular;
            StartPosition = FormStartPosition.CenterScreen;

            _topBar = new Panel { Dock = DockStyle.Top, Height = 58, Padding = new Padding(16, 11, 16, 11) };
            _topBar.Paint += (s, e) =>
            {
                using Pen p = new Pen(ThemeManager.CurrentPalette.StrokeColor, 1);
                e.Graphics.DrawLine(p, 0, _topBar.Height - 1, _topBar.Width, _topBar.Height - 1);
            };

            Panel logoPanel = new Panel { Dock = DockStyle.Left, Width = 36 };
            logoPanel.Paint += (s, e) => AppBrandLogo.DrawLogo(e.Graphics, new Rectangle(0, 1, 34, 34));

            Label lblBrand = new Label
            {
                Text = "TASk",
                Font = FontTitle,
                Dock = DockStyle.Left,
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(6, 5, 16, 0)
            };

            _segBox = new RoundedContainer
            {
                Dock = DockStyle.Left,
                Width = 395,
                Radius = 10,
                Padding = new Padding(3)
            };

            _btnTabSensors = new ApplePillButton
            {
                Text = "Cảm biến phần cứng",
                Dock = DockStyle.Left,
                Width = 165,
                Radius = 8,
                Font = FontUiBold
            };

            _btnTabPerf = new ApplePillButton
            {
                Text = "Hiệu năng",
                Dock = DockStyle.Left,
                Width = 108,
                Radius = 8,
                Font = FontUiRegular
            };

            _btnTabProcs = new ApplePillButton
            {
                Text = "Tiến trình",
                Dock = DockStyle.Fill,
                Radius = 8,
                Font = FontUiRegular
            };

            _btnTabSensors.Click += (s, e) => SwitchTab(0);
            _btnTabPerf.Click += (s, e) => SwitchTab(1);
            _btnTabProcs.Click += (s, e) => SwitchTab(2);

            _segBox.Controls.Add(_btnTabProcs);
            _segBox.Controls.Add(_btnTabPerf);
            _segBox.Controls.Add(_btnTabSensors);

            FlowLayoutPanel rightTools = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, WrapContents = false };

            _btnTheme = new ApplePillButton
            {
                Text = GetThemeButtonText(),
                Width = 66,
                Height = 34,
                Radius = 9,
                Font = FontUiRegular,
                Margin = new Padding(0, 0, 6, 0)
            };
            _btnTheme.Click += (s, e) => ThemeManager.ToggleMode();

            _btnAbout = new ApplePillButton
            {
                Text = "About",
                Width = 70,
                Height = 34,
                Radius = 9,
                Font = FontUiRegular,
                Margin = new Padding(0, 0, 6, 0)
            };
            _btnAbout.Click += (s, e) =>
            {
                using var dlg = new AboutDialog(showDontShowCheckbox: true);
                dlg.ShowDialog(this);
            };

            _btnTogglePanel = new ApplePillButton
            {
                Text = "Thu gọn biểu đồ",
                Width = 128,
                Height = 34,
                Radius = 9,
                Font = FontUiRegular,
                Margin = new Padding(0, 0, 6, 0)
            };
            _btnTogglePanel.Click += (s, e) => ToggleSubPanels();

            _btnResetMinMax = new ApplePillButton
            {
                Text = "Đặt lại Min/Max",
                Width = 122,
                Height = 34,
                Radius = 9,
                Font = FontUiRegular,
                Margin = new Padding(0, 0, 6, 0)
            };
            _btnResetMinMax.Click += (s, e) => { _service.ResetMinMax(); _sensorGraphs.Clear(); };

            _btnPause = new ApplePillButton
            {
                Text = "Tạm dừng",
                Width = 92,
                Height = 34,
                Radius = 9,
                Font = FontUiRegular
            };
            _btnPause.Click += (s, e) =>
            {
                _isPaused = !_isPaused;
                ApplyPauseButtonStyle();
            };

            rightTools.Controls.AddRange(new Control[] { _btnTheme, _btnAbout, _btnTogglePanel, _btnResetMinMax, _btnPause });

            _topBar.Controls.Add(rightTools);
            _topBar.Controls.Add(_segBox);
            _topBar.Controls.Add(lblBrand);
            _topBar.Controls.Add(logoPanel);

            _bottomBar = new Panel { Dock = DockStyle.Bottom, Height = 28, Padding = new Padding(20, 5, 20, 5) };
            _bottomBar.Paint += (s, e) =>
            {
                using Pen p = new Pen(ThemeManager.CurrentPalette.StrokeColor, 1);
                e.Graphics.DrawLine(p, 0, 0, _bottomBar.Width, 0);
            };
            _statusBarText = new Label { Text = "Đang khởi tạo cảm biến...", Font = GoogleFonts.Sans(8.5f), Dock = DockStyle.Fill };
            _bottomBar.Controls.Add(_statusBarText);

            Panel mainWrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16) };
            _pnlSensorsView = BuildSensorsView();
            _pnlPerfView = new PerformanceView { Dock = DockStyle.Fill, Visible = false };

            try
            {
                _pnlProcsView = new ProcessTreeView { Dock = DockStyle.Fill, Visible = false };
                mainWrap.Controls.Add(_pnlProcsView);
            }
            catch
            {
                _pnlProcsView = null;
            }

            mainWrap.Controls.Add(_pnlSensorsView);
            mainWrap.Controls.Add(_pnlPerfView);

            Controls.Add(mainWrap);
            Controls.Add(_bottomBar);
            Controls.Add(_topBar);
        }

        private static string GetThemeButtonText() =>
            ThemeManager.CurrentMode == ThemeMode.Dark ? "Sáng" : "Tối";

        private void ApplyThemeToForm()
        {
            var p = ThemeManager.CurrentPalette;
            ThemeManager.ApplyTitleBar(this, p.IsDark);

            BackColor = p.BgBase;
            ForeColor = p.TextMain;

            _topBar.BackColor = p.BgHeader;
            _bottomBar.BackColor = p.BgHeader;
            _statusBarText.ForeColor = p.TextSub;

            _segBox.FillColor = p.BgGroup;
            _segBox.BorderColor = p.StrokeColor;
            _segBox.Invalidate();

            _btnTheme.Text = GetThemeButtonText();
            StyleSecondaryButton(_btnTheme, p);
            StyleSecondaryButton(_btnAbout, p);
            StyleSecondaryButton(_btnTogglePanel, p);
            StyleSecondaryButton(_btnResetMinMax, p);
            ApplyPauseButtonStyle();

            StyleTabButton(_btnTabSensors, _activeTab == 0, p);
            StyleTabButton(_btnTabPerf, _activeTab == 1, p);
            StyleTabButton(_btnTabProcs, _activeTab == 2, p);

            _searchBox.FillColor = p.BgCard;
            _searchBox.BorderColor = p.StrokeColor;
            _searchBox.Invalidate();

            _txtSensorFilter.BackColor = p.BgCard;
            _txtSensorFilter.ForeColor = p.TextMain;

            _bottomGraphCard.FillColor = p.BgCard;
            _bottomGraphCard.BorderColor = p.StrokeColor;
            _bottomGraphCard.Invalidate();

            _lblSelectedSensorTitle.ForeColor = p.TextMain;
            _lblSelectedSensorStats.ForeColor = p.TextSub;
            _picSelectedSensorChart.BackColor = p.PlotBg;
            _picSelectedSensorChart.Invalidate();

            _gridCard.FillColor = p.BgCard;
            _gridCard.BorderColor = p.StrokeColor;
            _gridCard.Invalidate();

            // Ép lại màu nền & chữ cho toàn bộ DataGridView và từng hàng đang hiển thị
            _dgvSensors.BackgroundColor = p.BgCard;
            _dgvSensors.GridColor = p.GridLine;
            _dgvSensors.ColumnHeadersDefaultCellStyle.BackColor = p.BgGroup;
            _dgvSensors.ColumnHeadersDefaultCellStyle.ForeColor = p.TextSub;
            _dgvSensors.ColumnHeadersDefaultCellStyle.SelectionBackColor = p.BgGroup;

            _dgvSensors.DefaultCellStyle.BackColor = p.BgCard;
            _dgvSensors.DefaultCellStyle.ForeColor = p.TextMain;
            _dgvSensors.DefaultCellStyle.SelectionBackColor = p.BgSelect;
            _dgvSensors.DefaultCellStyle.SelectionForeColor = Color.White;

            _dgvSensors.RowsDefaultCellStyle.BackColor = p.BgCard;
            _dgvSensors.RowsDefaultCellStyle.ForeColor = p.TextMain;
            _dgvSensors.RowsDefaultCellStyle.SelectionBackColor = p.BgSelect;
            _dgvSensors.RowsDefaultCellStyle.SelectionForeColor = Color.White;

            _dgvSensors.AlternatingRowsDefaultCellStyle.BackColor = p.BgCard;
            _dgvSensors.AlternatingRowsDefaultCellStyle.ForeColor = p.TextMain;

            if (_dgvSensors.Columns["SensorName"] != null)
                _dgvSensors.Columns["SensorName"]!.DefaultCellStyle.ForeColor = p.TextMain;
            if (_dgvSensors.Columns["Category"] != null)
                _dgvSensors.Columns["Category"]!.DefaultCellStyle.ForeColor = p.TextSub;
            if (_dgvSensors.Columns["Current"] != null)
                _dgvSensors.Columns["Current"]!.DefaultCellStyle.ForeColor = p.TextMain;
            if (_dgvSensors.Columns["Min"] != null)
                _dgvSensors.Columns["Min"]!.DefaultCellStyle.ForeColor = p.TextSub;
            if (_dgvSensors.Columns["Max"] != null)
                _dgvSensors.Columns["Max"]!.DefaultCellStyle.ForeColor = p.AccentOrange;
            if (_dgvSensors.Columns["Average"] != null)
                _dgvSensors.Columns["Average"]!.DefaultCellStyle.ForeColor = p.TextSub;

            foreach (DataGridViewRow row in _dgvSensors.Rows)
            {
                row.DefaultCellStyle.BackColor = p.BgCard;
                row.DefaultCellStyle.ForeColor = p.TextMain;
            }

            _dgvSensors.Invalidate();
            _topBar.Invalidate();
            _bottomBar.Invalidate();
            Invalidate(true);
        }

        private void StyleSecondaryButton(ApplePillButton btn, ThemePalette p)
        {
            btn.NormalColor = p.BgGroup;
            btn.HoverColor = p.BgHover;
            btn.BorderColor = p.StrokeColor;
            btn.TextColor = p.TextMain;
            btn.Invalidate();
        }

        private void ApplyPauseButtonStyle()
        {
            var p = ThemeManager.CurrentPalette;
            _btnPause.Text = _isPaused ? "Tiếp tục" : "Tạm dừng";
            _btnPause.NormalColor = _isPaused ? Color.FromArgb(180, 83, 9) : p.BgGroup;
            _btnPause.HoverColor = _isPaused ? Color.FromArgb(202, 102, 18) : p.BgHover;
            _btnPause.BorderColor = p.StrokeColor;
            _btnPause.TextColor = _isPaused ? Color.White : p.TextMain;
            _btnPause.Invalidate();
        }

        private void SwitchTab(int tabIndex)
        {
            var p = ThemeManager.CurrentPalette;
            _activeTab = tabIndex;
            _pnlSensorsView.Visible = (tabIndex == 0);
            _pnlPerfView.Visible = (tabIndex == 1);
            if (_pnlProcsView != null)
            {
                _pnlProcsView.Visible = (tabIndex == 2);
                if (tabIndex == 2)
                    _pnlProcsView.BringToFront();
            }

            _btnResetMinMax.Visible = (tabIndex == 0);
            _btnTogglePanel.Visible = (tabIndex != 1);

            StyleTabButton(_btnTabSensors, tabIndex == 0, p);
            StyleTabButton(_btnTabPerf, tabIndex == 1, p);
            StyleTabButton(_btnTabProcs, tabIndex == 2, p);

            if (tabIndex != 1)
            {
                _btnTogglePanel.Text = _isSubPanelCollapsed
                    ? (tabIndex == 0 ? "Hiện biểu đồ" : "Hiện chi tiết")
                    : (tabIndex == 0 ? "Thu gọn biểu đồ" : "Thu gọn chi tiết");
            }
        }

        private void StyleTabButton(ApplePillButton btn, bool active, ThemePalette p)
        {
            btn.NormalColor = active ? p.AccentBlue : Color.Transparent;
            btn.HoverColor = active ? p.AccentBlueHover : p.BgHover;
            btn.TextColor = active ? Color.White : p.TextSub;
            btn.Font = active ? FontUiBold : FontUiRegular;
            btn.Invalidate();
        }

        private void ToggleSubPanels()
        {
            _isSubPanelCollapsed = !_isSubPanelCollapsed;
            _bottomGraphCard.Visible = !_isSubPanelCollapsed;
            _pnlProcsView?.SetInspectorCollapsed(_isSubPanelCollapsed);

            _btnTogglePanel.Text = _isSubPanelCollapsed
                ? (_activeTab == 0 ? "Hiện biểu đồ" : "Hiện chi tiết")
                : (_activeTab == 0 ? "Thu gọn biểu đồ" : "Thu gọn chi tiết");
        }

        private Panel BuildSensorsView()
        {
            var p = ThemeManager.CurrentPalette;
            Panel container = new Panel { Dock = DockStyle.Fill };

            Panel searchBarWrap = new Panel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(0, 0, 0, 10) };
            _searchBox = new RoundedContainer
            {
                Dock = DockStyle.Fill,
                Radius = 10,
                FillColor = p.BgCard,
                BorderColor = p.StrokeColor,
                Padding = new Padding(12, 6, 12, 6)
            };
            _txtSensorFilter = new TextBox
            {
                Dock = DockStyle.Fill,
                BackColor = p.BgCard,
                ForeColor = p.TextMain,
                BorderStyle = BorderStyle.None,
                Font = FontUiRegular,
                PlaceholderText = "Tìm kiếm cảm biến (CPU, GPU, Temperature, Clock, Power...) • Bấm vào tên phần cứng để thu gọn/mở rộng"
            };
            _txtSensorFilter.TextChanged += (s, e) => RenderSensorGrid();
            _searchBox.Controls.Add(_txtSensorFilter);
            searchBarWrap.Controls.Add(_searchBox);

            _bottomGraphCard = new RoundedContainer
            {
                Dock = DockStyle.Bottom,
                Height = 195,
                Radius = 12,
                FillColor = p.BgCard,
                BorderColor = p.StrokeColor,
                Padding = new Padding(16, 12, 16, 12)
            };

            Panel graphHead = new Panel { Dock = DockStyle.Top, Height = 26 };
            _lblSelectedSensorTitle = new Label { Text = "Chọn một cảm biến bên trên để phân tích biểu đồ thời gian thực", Font = FontUiBold, ForeColor = p.TextMain, Dock = DockStyle.Left, AutoSize = true };
            _lblSelectedSensorStats = new Label { Text = "", Font = FontNumber, ForeColor = p.TextSub, Dock = DockStyle.Right, AutoSize = true };
            graphHead.Controls.Add(_lblSelectedSensorStats);
            graphHead.Controls.Add(_lblSelectedSensorTitle);

            _picSelectedSensorChart = new ScientificChartBox
            {
                Dock = DockStyle.Fill,
                BackColor = p.PlotBg,
                AccentColor = p.AccentBlue,
                SampleIntervalSeconds = 1
            };

            _bottomGraphCard.Controls.Add(_picSelectedSensorChart);
            _bottomGraphCard.Controls.Add(graphHead);

            _dgvSensors = new SmoothGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = p.BgCard,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = p.GridLine,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                AllowUserToResizeColumns = false,
                AllowUserToOrderColumns = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                EnableHeadersVisualStyles = false,
                AutoGenerateColumns = false,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                RowTemplate = { Height = 34 },
                DataSource = _sensorBinding
            };

            _dgvSensors.DataError += (s, e) => { e.ThrowException = false; };
            _dgvSensors.RowPrePaint += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.RowIndex < _dgvSensors.Rows.Count)
                {
                    var pal = ThemeManager.CurrentPalette;
                    _dgvSensors.Rows[e.RowIndex].DefaultCellStyle.BackColor = pal.BgCard;
                    _dgvSensors.Rows[e.RowIndex].DefaultCellStyle.ForeColor = pal.TextMain;
                }
            };

            _dgvSensors.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = p.BgGroup,
                ForeColor = p.TextSub,
                Font = FontHeaderBold,
                Padding = new Padding(12, 0, 12, 0),
                SelectionBackColor = p.BgGroup,
                WrapMode = DataGridViewTriState.False
            };
            _dgvSensors.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            _dgvSensors.ColumnHeadersHeight = 38;

            _dgvSensors.DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = p.BgCard,
                ForeColor = p.TextMain,
                Font = FontNumber,
                SelectionBackColor = p.BgSelect,
                SelectionForeColor = Color.White,
                Padding = new Padding(12, 0, 12, 0),
                WrapMode = DataGridViewTriState.False
            };

            AddAlignedColumn(_dgvSensors, "SensorName", "SensorName", "Cảm biến phần cứng", 0, DataGridViewContentAlignment.MiddleLeft, FontUiRegular, p.TextMain, true);
            AddAlignedColumn(_dgvSensors, "Category", "Category", "Loại", 132, DataGridViewContentAlignment.MiddleLeft, GoogleFonts.Sans(8.5f), p.TextSub);
            AddAlignedColumn(_dgvSensors, "Current", "Current", "Hiện tại", 160, DataGridViewContentAlignment.MiddleRight, FontNumberBold, p.TextMain);
            AddAlignedColumn(_dgvSensors, "Min", "Min", "Thấp nhất", 142, DataGridViewContentAlignment.MiddleRight, FontNumber, p.TextSub);
            AddAlignedColumn(_dgvSensors, "Max", "Max", "Cao nhất", 142, DataGridViewContentAlignment.MiddleRight, FontNumber, p.AccentOrange);
            AddAlignedColumn(_dgvSensors, "Average", "Average", "Trung bình", 142, DataGridViewContentAlignment.MiddleRight, FontNumber, p.TextSub);

            _dgvSensors.CellPainting += OnSensorCellPainting;
            _dgvSensors.SelectionChanged += (s, e) => UpdateSelectedSensorGraph();
            _dgvSensors.CellClick += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.RowIndex < _sensorBinding.Count && _sensorBinding[e.RowIndex].IsGroupHeader)
                {
                    string groupKey = _sensorBinding[e.RowIndex].SensorName;
                    if (_collapsedGroups.Contains(groupKey)) _collapsedGroups.Remove(groupKey);
                    else _collapsedGroups.Add(groupKey);
                    RenderSensorGrid();
                }
            };

            _gridCard = new RoundedContainer
            {
                Dock = DockStyle.Fill,
                Radius = 12,
                FillColor = p.BgCard,
                BorderColor = p.StrokeColor,
                Padding = new Padding(2)
            };
            _gridCard.Controls.Add(_dgvSensors);

            Panel gridMargin = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 0, 0, 12) };
            gridMargin.Controls.Add(_gridCard);

            container.Controls.Add(gridMargin);
            container.Controls.Add(_bottomGraphCard);
            container.Controls.Add(searchBarWrap);
            return container;
        }

        private void AddAlignedColumn(DataGridView dgv, string name, string prop, string header, int width, DataGridViewContentAlignment align, Font cellFont, Color foreColor, bool fill = false)
        {
            var col = new DataGridViewTextBoxColumn
            {
                Name = name,
                DataPropertyName = prop,
                HeaderText = header,
                Resizable = DataGridViewTriState.False,
                SortMode = DataGridViewColumnSortMode.Programmatic,
                DefaultCellStyle = new DataGridViewCellStyle
                {
                    Alignment = align,
                    Font = cellFont,
                    ForeColor = foreColor,
                    Padding = new Padding(12, 0, 12, 0),
                    WrapMode = DataGridViewTriState.False
                }
            };
            col.HeaderCell.Style.Alignment = align;
            col.HeaderCell.Style.Padding = new Padding(12, 0, 12, 0);
            col.HeaderCell.Style.WrapMode = DataGridViewTriState.False;

            if (fill)
            {
                col.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                col.MinimumWidth = 220;
            }
            else
            {
                col.Width = width;
                col.MinimumWidth = width;
            }

            dgv.Columns.Add(col);
        }

        private void OnSensorCellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= _sensorBinding.Count || e.ColumnIndex < 0 || e.ColumnIndex >= _dgvSensors.Columns.Count) return;
            var p = ThemeManager.CurrentPalette;
            var item = _sensorBinding[e.RowIndex];
            e.Graphics!.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            if (item.IsGroupHeader)
            {
                e.PaintBackground(e.CellBounds, false);
                using (SolidBrush bg = new SolidBrush(p.BgGroup))
                    e.Graphics.FillRectangle(bg, e.CellBounds);

                if (e.ColumnIndex == 0)
                {
                    bool isCollapsed = _collapsedGroups.Contains(item.SensorName);
                    string arrow = isCollapsed ? "▸  " : "▾  ";
                    string cleanTitle = arrow + item.SensorName.Replace("[", "").Replace("]", "  • ");
                    Rectangle r = new Rectangle(e.CellBounds.X + 12, e.CellBounds.Y, e.CellBounds.Width - 12, e.CellBounds.Height);
                    TextRenderer.DrawText(e.Graphics, cleanTitle, FontUiBold, r, p.AccentBlue, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
                }
                e.Handled = true;
                return;
            }

            if (e.ColumnIndex == 2)
            {
                e.PaintBackground(e.CellBounds, true);
                bool isSelected = (e.State & DataGridViewElementStates.Selected) != 0;
                float ratio = Math.Clamp(item.RawValue / Math.Max(item.MaxScale, 1f), 0f, 1f);
                Color pillColor = GetSensorColor(item.Category, item.RawValue, p);

                int trackW = e.CellBounds.Width - 24;
                int trackY = e.CellBounds.Bottom - 5;
                Color trackCol = isSelected
                    ? Color.FromArgb(90, 255, 255, 255)
                    : (p.IsDark ? Color.FromArgb(52, 56, 68) : Color.FromArgb(215, 222, 234));
                using (SolidBrush track = new SolidBrush(trackCol))
                    e.Graphics.FillRectangle(track, e.CellBounds.X + 12, trackY, trackW, 3);

                int fillW = (int)(trackW * ratio);
                if (fillW > 0)
                {
                    using SolidBrush fill = new SolidBrush(isSelected ? Color.White : pillColor);
                    e.Graphics.FillRectangle(fill, e.CellBounds.X + 12, trackY, fillW, 3);
                }

                Rectangle textRect = new Rectangle(e.CellBounds.X + 10, e.CellBounds.Y, e.CellBounds.Width - 22, e.CellBounds.Height - 4);
                TextRenderer.DrawText(e.Graphics, item.Current, FontNumberBold, textRect, isSelected ? Color.White : p.TextMain, TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
                e.Handled = true;
            }
        }

        private Color GetSensorColor(string category, float value, ThemePalette p)
        {
            if (category == "Temperature")
                return value >= 85 ? p.AccentRed : (value >= 70 ? p.AccentOrange : p.AccentGreen);
            if (category == "Load")
                return value >= 85 ? p.AccentRed : (value >= 50 ? p.AccentOrange : p.AccentBlue);
            return p.AccentBlue;
        }

        private async Task PollHardwareAsync()
        {
            if (_isPaused || _isBusy) return;
            _isBusy = true;

            try
            {
                var result = await Task.Run(() =>
                {
                    var sensors = _service.CollectHardwareSensors();
                    var procs = _service.CollectProcesses();
                    return (sensors, procs);
                });

                _allSensors = result.sensors;

                foreach (var s in _allSensors.Where(x => !x.IsGroupHeader))
                {
                    if (!_sensorGraphs.TryGetValue(s.SensorName, out var q))
                    {
                        q = new Queue<float>(Enumerable.Repeat(s.RawValue, 61));
                        _sensorGraphs[s.SensorName] = q;
                    }
                    q.Dequeue();
                    q.Enqueue(s.RawValue);
                }

                int sensorCount = _allSensors.Count(x => !x.IsGroupHeader);
                _statusBarText.Text = $"Cảm biến hoạt động: {sensorCount}   •   Tiến trình: {result.procs.Processes.Count}   •   Ổ đĩa: {result.procs.TotalDiskKBs:0.0} KB/s   •   Mạng: {result.procs.NetKBs:0.0} KB/s";

                _pnlPerfView.UpdateTelemetry(_allSensors, result.procs.TotalDiskKBs, result.procs.NetKBs, result.procs.Processes.Count);

                if (_activeTab == 0)
                {
                    RenderSensorGrid();
                    UpdateSelectedSensorGraph();
                }
                else if (_activeTab == 2)
                {
                    _pnlProcsView?.UpdateProcesses(result.procs.Processes);
                }
            }
            finally
            {
                _isBusy = false;
            }
        }

        private void RenderSensorGrid()
        {
            string kw = _txtSensorFilter.Text.Trim().ToLower();
            var visibleRows = new List<SensorRow>();
            bool currentGroupCollapsed = false;

            foreach (var row in _allSensors)
            {
                if (row.IsGroupHeader)
                {
                    currentGroupCollapsed = _collapsedGroups.Contains(row.SensorName);
                    visibleRows.Add(row);
                }
                else if (!currentGroupCollapsed)
                {
                    if (string.IsNullOrEmpty(kw) || row.SensorName.ToLower().Contains(kw) || row.Category.ToLower().Contains(kw))
                        visibleRows.Add(row);
                }
            }

            int scrollIdx = _dgvSensors.FirstDisplayedScrollingRowIndex;
            _dgvSensors.SuspendLayout();
            if (_bindingCountChanged(_sensorBinding.Count, visibleRows.Count))
                _dgvSensors.ClearSelection();

            while (_sensorBinding.Count > visibleRows.Count) _sensorBinding.RemoveAt(_sensorBinding.Count - 1);
            for (int i = 0; i < visibleRows.Count; i++)
            {
                if (i < _sensorBinding.Count) _sensorBinding[i] = visibleRows[i];
                else _sensorBinding.Add(visibleRows[i]);
            }
            _dgvSensors.ResumeLayout();

            if (scrollIdx >= 0 && scrollIdx < _dgvSensors.Rows.Count)
                _dgvSensors.FirstDisplayedScrollingRowIndex = scrollIdx;

            if (!string.IsNullOrEmpty(_selectedSensorKey))
            {
                foreach (DataGridViewRow r in _dgvSensors.Rows)
                {
                    if (r.DataBoundItem is SensorRow sr && sr.SensorName == _selectedSensorKey)
                    {
                        r.Selected = true;
                        break;
                    }
                }
            }
        }

        private static bool _bindingCountChanged(int oldCount, int newCount) => oldCount != newCount;

        private void UpdateSelectedSensorGraph()
        {
            if (_dgvSensors.SelectedRows.Count == 0 || _dgvSensors.SelectedRows[0].DataBoundItem is not SensorRow sr || sr.IsGroupHeader)
                return;

            var p = ThemeManager.CurrentPalette;
            _selectedSensorKey = sr.SensorName;
            _lblSelectedSensorTitle.Text = $"{sr.SensorName.Trim()} ({sr.Category})";
            _lblSelectedSensorStats.Text = $"Hiện tại: {sr.Current}   •   Thấp nhất: {sr.Min}   •   Cao nhất: {sr.Max}   •   TB: {sr.Average}";

            if (_sensorGraphs.TryGetValue(_selectedSensorKey, out var q))
            {
                string unit = ExtractUnit(sr.Current);
                _picSelectedSensorChart.AccentColor = GetSensorColor(sr.Category, sr.RawValue, p);
                _picSelectedSensorChart.Unit = unit;
                _picSelectedSensorChart.FixedMaxScale = sr.MaxScale;
                _picSelectedSensorChart.SetData(q.ToArray());
            }
        }

        private static string ExtractUnit(string formatted)
        {
            int idx = formatted.IndexOf(' ');
            return idx > 0 ? formatted[(idx + 1)..].Trim() : "";
        }
    }
}