using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace task
{
    public class ProcessTreeView : Panel
    {
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool IsWow64Process(IntPtr hProcess, out bool wow64Process);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern bool Process32First(IntPtr hSnapshot, ref PROCESSENTRY32 lppe);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern bool Process32Next(IntPtr hSnapshot, ref PROCESSENTRY32 lppe);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct PROCESSENTRY32
        {
            public uint dwSize;
            public uint cntUsage;
            public uint th32ProcessID;
            public IntPtr th32DefaultHeapID;
            public uint th32ModuleID;
            public uint cntThreads;
            public uint th32ParentProcessID;
            public int pcPriClassBase;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szExeFile;
        }

        private static readonly Color ApplePurple = Color.FromArgb(147, 51, 234);

        private readonly Font FontUiRegular = GoogleFonts.Sans(9.2f, FontStyle.Regular);
        private readonly Font FontUiBold = GoogleFonts.Sans(9.2f, FontStyle.Bold);
        private readonly Font FontHeaderBold = GoogleFonts.Sans(8.5f, FontStyle.Bold);
        private readonly Font FontTitle = GoogleFonts.Sans(11.5f, FontStyle.Bold);
        private readonly Font FontNumber = GoogleFonts.Mono(9f, FontStyle.Regular);
        private readonly Font FontNumberBold = GoogleFonts.Mono(9f, FontStyle.Bold);

        private readonly BindingList<ScientificProcessRow> _binding = new();
        private List<ScientificProcessRow> _allRows = new();
        private readonly Dictionary<int, Queue<float>> _cpuHistory = new();
        private readonly Dictionary<int, Queue<float>> _ramHistory = new();
        private readonly ToolTip _tip = new();

        private Panel _leftArea = null!;
        private Panel _topControls = null!;
        private FlowLayoutPanel _filterPills = null!;
        private RoundedContainer _searchBox = null!;
        private RoundedContainer _gridCard = null!;
        private Panel _headerBox = null!;
        private Panel _iconWrap = null!;
        private Panel _titleStack = null!;
        private TableLayoutPanel _specTable = null!;
        private TableLayoutPanel _prioRow = null!;
        private TableLayoutPanel _actionBar = null!;

        private ApplePillButton _btnFilterAll = null!, _btnFilterApps = null!, _btnFilterBg = null!, _btnFilterSys = null!, _btnTreeMode = null!;
        private ApplePillButton _btnFolder = null!, _btnKill = null!, _btnKillTree = null!;
        private TextBox _txtSearch = null!, _txtExePath = null!;
        private SmoothGridView _dgv = null!;
        private RoundedContainer _inspectorCard = null!;
        private Label _lblHead = null!, _lblPrioCap = null!, _lblPathCap = null!;
        private PictureBox _picIcon = null!;
        private Label _lblName = null!, _lblMetaBadge = null!;
        private DualMetricChartBox _dualChart = null!;
        private Label _lblCpu = null!, _lblRam = null!, _lblDisk = null!, _lblParent = null!, _lblThreads = null!, _lblUptime = null!;
        private ComboBox _cboPriority = null!;

        private int _filterCategory = 0;
        private bool _treeMode = false;
        private string _sortCol = "Cpu";
        private bool _sortAsc = false;
        private int _selectedPid = -1;
        private bool _updatingPriorityUi = false;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Action? RequestImmediateRefresh { get; set; }

        public ProcessTreeView()
        {
            Dock = DockStyle.Fill;
            BuildUI();
            ApplyThemeColors();

            ThemeManager.ThemeChanged += OnThemeChanged;
            Disposed += (s, e) => ThemeManager.ThemeChanged -= OnThemeChanged;
        }

        private void OnThemeChanged()
        {
            if (IsDisposed) return;
            if (InvokeRequired) { BeginInvoke(ApplyThemeColors); return; }
            ApplyThemeColors();
        }

        public void SetInspectorCollapsed(bool collapsed)
        {
            _inspectorCard.Visible = !collapsed;
        }

        private void BuildUI()
        {
            var p = ThemeManager.CurrentPalette;

            _inspectorCard = new RoundedContainer
            {
                Dock = DockStyle.Right,
                Width = 445,
                Radius = 12,
                FillColor = p.BgCard,
                BorderColor = p.StrokeColor,
                Padding = new Padding(18, 16, 18, 16)
            };

            _lblHead = new Label
            {
                Text = "Phân tích kỹ thuật & Điều khiển",
                Font = FontUiBold,
                ForeColor = p.TextSub,
                Dock = DockStyle.Top,
                Height = 24,
                UseMnemonic = false
            };

            _headerBox = new Panel { Dock = DockStyle.Top, Height = 60, Padding = new Padding(0, 6, 0, 6) };
            _iconWrap = new Panel { Dock = DockStyle.Left, Width = 52 };
            _picIcon = new PictureBox { Size = new Size(42, 42), Location = new Point(0, 3), SizeMode = PictureBoxSizeMode.Zoom };
            _iconWrap.Controls.Add(_picIcon);

            _titleStack = new Panel { Dock = DockStyle.Fill };
            _lblName = new Label
            {
                Text = "Chọn một tiến trình",
                Font = FontTitle,
                ForeColor = p.TextMain,
                Dock = DockStyle.Top,
                Height = 26,
                AutoEllipsis = true
            };
            _lblMetaBadge = new Label
            {
                Text = "PID: -- • Kiến trúc: --",
                Font = GoogleFonts.Sans(8.5f, FontStyle.Bold),
                ForeColor = p.AccentBlue,
                Dock = DockStyle.Fill
            };
            _titleStack.Controls.Add(_lblMetaBadge);
            _titleStack.Controls.Add(_lblName);
            _headerBox.Controls.Add(_titleStack);
            _headerBox.Controls.Add(_iconWrap);

            _dualChart = new DualMetricChartBox
            {
                Dock = DockStyle.Top,
                Height = 136,
                BackColor = p.BgCard
            };

            _specTable = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 192,
                ColumnCount = 2,
                RowCount = 6,
                Padding = new Padding(0, 8, 0, 4)
            };
            _specTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            _specTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            for (int r = 0; r < 6; r++)
                _specTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / 6f));

            _lblCpu = AddMetricRow(_specTable, 0, "Mức chiếm dụng CPU");
            _lblRam = AddMetricRow(_specTable, 1, "Bộ nhớ thực (RAM)");
            _lblDisk = AddMetricRow(_specTable, 2, "Băng thông đọc/ghi đĩa");
            _lblParent = AddMetricRow(_specTable, 3, "Tiến trình cha (Parent)");
            _lblThreads = AddMetricRow(_specTable, 4, "Số luồng xử lý");
            _lblUptime = AddMetricRow(_specTable, 5, "Thời gian hoạt động");

            _prioRow = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 38,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(0, 4, 0, 4)
            };
            _prioRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            _prioRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));

            _lblPrioCap = new Label
            {
                Text = "Mức ưu tiên CPU:",
                ForeColor = p.TextSub,
                Font = FontUiRegular,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
            _cboPriority = new ComboBox
            {
                Dock = DockStyle.Fill,
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = p.BgGroup,
                ForeColor = p.TextMain,
                FlatStyle = FlatStyle.Flat,
                Font = GoogleFonts.Sans(9f, FontStyle.Bold)
            };
            _cboPriority.Items.AddRange(new object[] { "Realtime", "High", "AboveNormal", "Normal", "BelowNormal", "Idle" });
            _cboPriority.SelectedIndexChanged += OnPriorityChanged;
            _prioRow.Controls.Add(_lblPrioCap, 0, 0);
            _prioRow.Controls.Add(_cboPriority, 1, 0);

            _lblPathCap = new Label
            {
                Text = "Đường dẫn tệp thực thi (.exe)",
                Font = GoogleFonts.Sans(8.5f),
                ForeColor = p.TextSub,
                Dock = DockStyle.Top,
                Height = 22,
                Padding = new Padding(0, 4, 0, 0)
            };
            _txtExePath = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = p.PlotBg,
                ForeColor = p.TextMain,
                BorderStyle = BorderStyle.FixedSingle,
                Font = GoogleFonts.Mono(8.3f)
            };

            _actionBar = new TableLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 44,
                ColumnCount = 3,
                RowCount = 1,
                Padding = new Padding(0, 8, 0, 0)
            };
            _actionBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 31f));
            _actionBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36f));
            _actionBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33f));

            _btnFolder = new ApplePillButton
            {
                Text = "Mở thư mục",
                Dock = DockStyle.Fill,
                Radius = 8,
                NormalColor = p.BgGroup,
                HoverColor = p.BgHover,
                BorderColor = p.StrokeColor,
                TextColor = p.TextMain,
                Font = FontUiRegular,
                Margin = new Padding(0, 0, 6, 0)
            };
            _btnFolder.Click += (s, e) => OpenProcessFolder();

            _btnKill = new ApplePillButton
            {
                Text = "Thoát tiến trình",
                Dock = DockStyle.Fill,
                Radius = 8,
                NormalColor = p.AccentRed,
                HoverColor = Color.FromArgb(220, 38, 38),
                TextColor = Color.White,
                Font = FontUiBold,
                Margin = new Padding(0, 0, 6, 0)
            };
            _btnKill.Click += (s, e) => KillProcess(entireTree: false);

            _btnKillTree = new ApplePillButton
            {
                Text = "Diệt cả nhánh",
                Dock = DockStyle.Fill,
                Radius = 8,
                NormalColor = Color.FromArgb(153, 27, 27),
                HoverColor = p.AccentRed,
                TextColor = Color.White,
                Font = FontUiBold,
                Margin = new Padding(0)
            };
            _btnKillTree.Click += (s, e) => KillProcess(entireTree: true);

            _actionBar.Controls.Add(_btnFolder, 0, 0);
            _actionBar.Controls.Add(_btnKill, 1, 0);
            _actionBar.Controls.Add(_btnKillTree, 2, 0);

            _inspectorCard.Controls.Add(_txtExePath);
            _inspectorCard.Controls.Add(_lblPathCap);
            _inspectorCard.Controls.Add(_prioRow);
            _inspectorCard.Controls.Add(_specTable);
            _inspectorCard.Controls.Add(_dualChart);
            _inspectorCard.Controls.Add(_headerBox);
            _inspectorCard.Controls.Add(_lblHead);
            _inspectorCard.Controls.Add(_actionBar);

            _leftArea = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 0, 14, 0) };

            _topControls = new Panel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(0, 0, 0, 10) };

            _filterPills = new FlowLayoutPanel { Dock = DockStyle.Left, AutoSize = true, WrapContents = false };
            _btnFilterAll = CreateFilterPill("Tất cả", 104, _filterCategory == 0, p);
            _btnFilterApps = CreateFilterPill("Ứng dụng", 118, _filterCategory == 1, p);
            _btnFilterBg = CreateFilterPill("Nền", 102, _filterCategory == 2, p);
            _btnFilterSys = CreateFilterPill("Hệ thống", 116, _filterCategory == 3, p);

            _btnFilterAll.Click += (s, e) => SetFilterCategory(0);
            _btnFilterApps.Click += (s, e) => SetFilterCategory(1);
            _btnFilterBg.Click += (s, e) => SetFilterCategory(2);
            _btnFilterSys.Click += (s, e) => SetFilterCategory(3);

            _btnTreeMode = new ApplePillButton
            {
                Text = "Cây tiến trình",
                Width = 118,
                Height = 34,
                Radius = 9,
                Font = FontUiRegular,
                Margin = new Padding(8, 0, 8, 0)
            };
            _btnTreeMode.Click += (s, e) =>
            {
                _treeMode = !_treeMode;
                ApplyTreeModeButtonStyle(ThemeManager.CurrentPalette);
                RenderGrid();
            };

            _filterPills.Controls.AddRange(new Control[] { _btnFilterAll, _btnFilterApps, _btnFilterBg, _btnFilterSys, _btnTreeMode });

            _searchBox = new RoundedContainer
            {
                Dock = DockStyle.Fill,
                Radius = 9,
                FillColor = p.BgCard,
                BorderColor = p.StrokeColor,
                Padding = new Padding(12, 6, 12, 6)
            };
            _txtSearch = new TextBox
            {
                Dock = DockStyle.Fill,
                BackColor = p.BgCard,
                ForeColor = p.TextMain,
                BorderStyle = BorderStyle.None,
                Font = FontUiRegular,
                PlaceholderText = "Tìm tên tiến trình hoặc PID..."
            };
            _txtSearch.TextChanged += (s, e) => RenderGrid();
            _searchBox.Controls.Add(_txtSearch);

            _topControls.Controls.Add(_searchBox);
            _topControls.Controls.Add(_filterPills);

            _dgv = new SmoothGridView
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
                RowTemplate = { Height = 38 },
                DataSource = _binding
            };

            _dgv.DataError += (s, e) => { e.ThrowException = false; };
            _dgv.RowPrePaint += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.RowIndex < _dgv.Rows.Count)
                {
                    var pal = ThemeManager.CurrentPalette;
                    _dgv.Rows[e.RowIndex].DefaultCellStyle.BackColor = pal.BgCard;
                    _dgv.Rows[e.RowIndex].DefaultCellStyle.ForeColor = pal.TextMain;
                }
            };

            _dgv.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = p.BgGroup,
                ForeColor = p.TextSub,
                Font = FontHeaderBold,
                SelectionBackColor = p.BgGroup,
                WrapMode = DataGridViewTriState.False
            };
            _dgv.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            _dgv.ColumnHeadersHeight = 38;

            _dgv.DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = p.BgCard,
                ForeColor = p.TextMain,
                Font = FontNumber,
                SelectionBackColor = p.BgSelect,
                SelectionForeColor = Color.White,
                WrapMode = DataGridViewTriState.False
            };

            var colIcon = new DataGridViewImageColumn
            {
                Name = "Icon",
                DataPropertyName = "Icon",
                HeaderText = "",
                Width = 42,
                MinimumWidth = 42,
                Resizable = DataGridViewTriState.False,
                ImageLayout = DataGridViewImageCellLayout.Zoom,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            colIcon.DefaultCellStyle.Padding = new Padding(10, 6, 4, 6);
            _dgv.Columns.Add(colIcon);

            AddColumn("DisplayName", "DisplayName", "Tên tiến trình", 0, DataGridViewContentAlignment.MiddleLeft, FontUiBold, p.TextMain, true);
            AddColumn("Pid", "Pid", "PID", 88, DataGridViewContentAlignment.MiddleRight, FontNumber, p.TextSub);
            AddColumn("Cpu", "Cpu", "% CPU ▼", 118, DataGridViewContentAlignment.MiddleRight, FontNumberBold, p.TextMain);
            AddColumn("RamMB", "RamMB", "Bộ nhớ", 128, DataGridViewContentAlignment.MiddleRight, FontNumberBold, p.TextMain);
            AddColumn("DiskKBs", "DiskKBs", "Tốc độ đĩa", 132, DataGridViewContentAlignment.MiddleRight, FontNumber, p.TextSub);
            AddColumn("PowerImpact", "PowerImpact", "Tác động điện", 145, DataGridViewContentAlignment.MiddleCenter, GoogleFonts.Sans(8.2f, FontStyle.Bold), p.TextSub);

            _dgv.CellPainting += OnCellPainting;
            _dgv.ColumnHeaderMouseClick += (s, e) =>
            {
                if (_treeMode || e.ColumnIndex < 0 || e.ColumnIndex >= _dgv.Columns.Count) return;
                string col = _dgv.Columns[e.ColumnIndex].Name;
                if (string.IsNullOrEmpty(col) || col == "Icon") return;
                if (_sortCol == col) _sortAsc = !_sortAsc;
                else { _sortCol = col; _sortAsc = (col == "DisplayName" || col == "Pid"); }

                foreach (DataGridViewColumn c in _dgv.Columns)
                {
                    c.HeaderText = c.HeaderText.Replace(" ▲", "").Replace(" ▼", "");
                    if (c.Name == _sortCol) c.HeaderText += _sortAsc ? " ▲" : " ▼";
                }
                RenderGrid();
            };
            _dgv.SelectionChanged += (s, e) => UpdateInspector();

            _gridCard = new RoundedContainer
            {
                Dock = DockStyle.Fill,
                Radius = 12,
                FillColor = p.BgCard,
                BorderColor = p.StrokeColor,
                Padding = new Padding(2)
            };
            _gridCard.Controls.Add(_dgv);

            _leftArea.Controls.Add(_gridCard);
            _leftArea.Controls.Add(_topControls);

            Controls.Add(_leftArea);
            Controls.Add(_inspectorCard);
        }

        private void ApplyThemeColors()
        {
            var p = ThemeManager.CurrentPalette;

            BackColor = p.BgBase;
            ForeColor = p.TextMain;
            _leftArea.BackColor = p.BgBase;
            _topControls.BackColor = p.BgBase;
            _filterPills.BackColor = p.BgBase;

            _inspectorCard.FillColor = p.BgCard;
            _inspectorCard.BorderColor = p.StrokeColor;
            _inspectorCard.Invalidate();

            _lblHead.ForeColor = p.TextSub;
            _headerBox.BackColor = p.BgCard;
            _iconWrap.BackColor = p.BgCard;
            _titleStack.BackColor = p.BgCard;
            _lblName.ForeColor = p.TextMain;
            _lblMetaBadge.ForeColor = p.AccentBlue;

            _dualChart.BackColor = p.BgCard;
            _dualChart.Invalidate();

            _specTable.BackColor = p.BgCard;
            foreach (Control c in _specTable.Controls)
            {
                if (c is Label lbl)
                {
                    if (lbl == _lblCpu || lbl == _lblRam || lbl == _lblDisk || lbl == _lblParent || lbl == _lblThreads || lbl == _lblUptime)
                        lbl.ForeColor = p.TextMain;
                    else
                        lbl.ForeColor = p.TextSub;
                }
            }

            _prioRow.BackColor = p.BgCard;
            _lblPrioCap.ForeColor = p.TextSub;
            _cboPriority.BackColor = p.BgGroup;
            _cboPriority.ForeColor = p.TextMain;

            _lblPathCap.ForeColor = p.TextSub;
            _txtExePath.BackColor = p.PlotBg;
            _txtExePath.ForeColor = p.TextMain;

            _actionBar.BackColor = p.BgCard;
            _btnFolder.NormalColor = p.BgGroup;
            _btnFolder.HoverColor = p.BgHover;
            _btnFolder.BorderColor = p.StrokeColor;
            _btnFolder.TextColor = p.TextMain;
            _btnFolder.Invalidate();

            ApplePillButton[] filterBtns = { _btnFilterAll, _btnFilterApps, _btnFilterBg, _btnFilterSys };
            for (int i = 0; i < filterBtns.Length; i++)
                ApplyFilterPillStyle(filterBtns[i], i == _filterCategory, p);

            ApplyTreeModeButtonStyle(p);

            _searchBox.FillColor = p.BgCard;
            _searchBox.BorderColor = p.StrokeColor;
            _searchBox.Invalidate();

            _txtSearch.BackColor = p.BgCard;
            _txtSearch.ForeColor = p.TextMain;

            _gridCard.FillColor = p.BgCard;
            _gridCard.BorderColor = p.StrokeColor;
            _gridCard.Invalidate();

            _dgv.BackgroundColor = p.BgCard;
            _dgv.GridColor = p.GridLine;
            _dgv.ColumnHeadersDefaultCellStyle.BackColor = p.BgGroup;
            _dgv.ColumnHeadersDefaultCellStyle.ForeColor = p.TextSub;
            _dgv.ColumnHeadersDefaultCellStyle.SelectionBackColor = p.BgGroup;

            _dgv.DefaultCellStyle.BackColor = p.BgCard;
            _dgv.DefaultCellStyle.ForeColor = p.TextMain;
            _dgv.DefaultCellStyle.SelectionBackColor = p.BgSelect;
            _dgv.DefaultCellStyle.SelectionForeColor = Color.White;

            _dgv.RowsDefaultCellStyle.BackColor = p.BgCard;
            _dgv.RowsDefaultCellStyle.ForeColor = p.TextMain;
            _dgv.RowsDefaultCellStyle.SelectionBackColor = p.BgSelect;
            _dgv.RowsDefaultCellStyle.SelectionForeColor = Color.White;

            _dgv.AlternatingRowsDefaultCellStyle.BackColor = p.BgCard;
            _dgv.AlternatingRowsDefaultCellStyle.ForeColor = p.TextMain;

            if (_dgv.Columns["DisplayName"] != null)
                _dgv.Columns["DisplayName"]!.DefaultCellStyle.ForeColor = p.TextMain;
            if (_dgv.Columns["Pid"] != null)
                _dgv.Columns["Pid"]!.DefaultCellStyle.ForeColor = p.TextSub;
            if (_dgv.Columns["Cpu"] != null)
                _dgv.Columns["Cpu"]!.DefaultCellStyle.ForeColor = p.TextMain;
            if (_dgv.Columns["RamMB"] != null)
                _dgv.Columns["RamMB"]!.DefaultCellStyle.ForeColor = p.TextMain;
            if (_dgv.Columns["DiskKBs"] != null)
                _dgv.Columns["DiskKBs"]!.DefaultCellStyle.ForeColor = p.TextSub;
            if (_dgv.Columns["PowerImpact"] != null)
                _dgv.Columns["PowerImpact"]!.DefaultCellStyle.ForeColor = p.TextSub;

            foreach (DataGridViewRow row in _dgv.Rows)
            {
                row.DefaultCellStyle.BackColor = p.BgCard;
                row.DefaultCellStyle.ForeColor = p.TextMain;
            }

            _dgv.Invalidate();
            Invalidate(true);
        }

        private void ApplyFilterPillStyle(ApplePillButton btn, bool active, ThemePalette p)
        {
            btn.NormalColor = active ? p.AccentBlue : p.BgCard;
            btn.HoverColor = active ? p.AccentBlueHover : p.BgHover;
            btn.BorderColor = active ? Color.Transparent : p.StrokeColor;
            btn.TextColor = active ? Color.White : p.TextSub;
            btn.Font = active ? FontUiBold : FontUiRegular;
            btn.Invalidate();
        }

        private void ApplyTreeModeButtonStyle(ThemePalette p)
        {
            _btnTreeMode.NormalColor = _treeMode ? ApplePurple : p.BgCard;
            _btnTreeMode.HoverColor = _treeMode ? Color.FromArgb(126, 34, 206) : p.BgHover;
            _btnTreeMode.BorderColor = _treeMode ? Color.Transparent : p.StrokeColor;
            _btnTreeMode.TextColor = _treeMode ? Color.White : p.TextSub;
            _btnTreeMode.Font = _treeMode ? FontUiBold : FontUiRegular;
            _btnTreeMode.Invalidate();
        }

        private ApplePillButton CreateFilterPill(string text, int width, bool active, ThemePalette p)
        {
            var btn = new ApplePillButton
            {
                Text = text,
                Width = width,
                Height = 34,
                Radius = 9,
                Margin = new Padding(0, 0, 6, 0)
            };
            ApplyFilterPillStyle(btn, active, p);
            return btn;
        }

        private void SetFilterCategory(int cat)
        {
            var p = ThemeManager.CurrentPalette;
            _filterCategory = cat;
            ApplePillButton[] btns = { _btnFilterAll, _btnFilterApps, _btnFilterBg, _btnFilterSys };
            for (int i = 0; i < btns.Length; i++)
                ApplyFilterPillStyle(btns[i], i == cat, p);
            RenderGrid();
        }

        private void AddColumn(string name, string prop, string header, int width, DataGridViewContentAlignment align, Font font, Color color, bool fill = false)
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
                    Font = font,
                    ForeColor = color,
                    Padding = new Padding(10, 0, 10, 0),
                    WrapMode = DataGridViewTriState.False
                }
            };
            col.HeaderCell.Style.Alignment = align;
            col.HeaderCell.Style.Padding = new Padding(10, 0, 10, 0);
            col.HeaderCell.Style.WrapMode = DataGridViewTriState.False;

            if (fill)
            {
                col.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                col.MinimumWidth = 170;
            }
            else
            {
                col.Width = width;
                col.MinimumWidth = width;
            }
            _dgv.Columns.Add(col);
        }

        private Label AddMetricRow(TableLayoutPanel tbl, int row, string key)
        {
            var p = ThemeManager.CurrentPalette;
            Label k = new Label
            {
                Text = key,
                ForeColor = p.TextSub,
                Font = FontUiRegular,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            };
            Label v = new Label
            {
                Text = "--",
                ForeColor = p.TextMain,
                Font = FontNumberBold,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight,
                AutoEllipsis = true
            };
            tbl.Controls.Add(k, 0, row);
            tbl.Controls.Add(v, 1, row);
            return v;
        }

        private static Dictionary<int, int> GetParentProcessMap()
        {
            var map = new Dictionary<int, int>();
            IntPtr snap = CreateToolhelp32Snapshot(2, 0);
            if (snap == IntPtr.Zero || snap == new IntPtr(-1)) return map;

            try
            {
                PROCESSENTRY32 pe = new PROCESSENTRY32 { dwSize = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32)) };
                if (Process32First(snap, ref pe))
                {
                    do
                    {
                        map[(int)pe.th32ProcessID] = (int)pe.th32ParentProcessID;
                    } while (Process32Next(snap, ref pe));
                }
            }
            finally
            {
                CloseHandle(snap);
            }
            return map;
        }

        public void UpdateProcesses(List<ProcessInfo> rawList)
        {
            if (rawList == null) return;

            var parentMap = GetParentProcessMap();
            var nameByPid = rawList.ToDictionary(x => x.Pid, x => x.Name);
            var enriched = new List<ScientificProcessRow>(rawList.Count);

            foreach (var p in rawList)
            {
                if (!_cpuHistory.TryGetValue(p.Pid, out var cq))
                {
                    cq = new Queue<float>(Enumerable.Repeat(0f, 50));
                    _cpuHistory[p.Pid] = cq;
                }
                cq.Dequeue();
                cq.Enqueue((float)p.Cpu);

                if (!_ramHistory.TryGetValue(p.Pid, out var rq))
                {
                    rq = new Queue<float>(Enumerable.Repeat((float)p.RamMB, 50));
                    _ramHistory[p.Pid] = rq;
                }
                rq.Dequeue();
                rq.Enqueue((float)p.RamMB);

                parentMap.TryGetValue(p.Pid, out int ppid);
                string parentName = ppid > 0 && nameByPid.TryGetValue(ppid, out var pn)
                    ? $"{pn} ({ppid})"
                    : (ppid > 0 ? $"PID {ppid}" : "System Root");

                int cat = ClassifyProcess(p);
                double powerScore = p.Cpu * 2.2 + (p.DiskKBs / 1024.0) * 1.5;
                string impact = powerScore >= 35 ? "Rất cao" : (powerScore >= 12 ? "Cao" : (powerScore >= 2.5 ? "Trung bình" : "Thấp"));

                enriched.Add(new ScientificProcessRow
                {
                    Pid = p.Pid,
                    ParentPid = ppid,
                    ParentDisplay = parentName,
                    Name = p.Name,
                    DisplayName = p.Name,
                    Icon = p.Icon,
                    Cpu = p.Cpu,
                    RamMB = p.RamMB,
                    DiskKBs = p.DiskKBs,
                    Threads = p.Threads,
                    Priority = p.Priority,
                    Uptime = p.Uptime,
                    FilePath = p.FilePath,
                    Category = cat,
                    PowerImpact = impact
                });
            }

            _allRows = enriched;

            int appCount = _allRows.Count(x => x.Category == 1);
            int bgCount = _allRows.Count(x => x.Category == 2);
            int sysCount = _allRows.Count(x => x.Category == 3);

            _btnFilterAll.Text = $"Tất cả ({_allRows.Count})";
            _btnFilterApps.Text = $"Ứng dụng ({appCount})";
            _btnFilterBg.Text = $"Nền ({bgCount})";
            _btnFilterSys.Text = $"Hệ thống ({sysCount})";

            RenderGrid();
            UpdateInspector();
        }

        private static int ClassifyProcess(ProcessInfo p)
        {
            string path = p.FilePath ?? "";
            string name = p.Name.ToLower();
            if (p.Pid <= 4 || name is "system" or "registry" or "smss" or "csrss" or "wininit" or "services" or "lsass" or "svchost" or "dwm" or "fontdrvhost" or "memory compression")
                return 3;
            if (path.StartsWith(@"C:\Windows", StringComparison.OrdinalIgnoreCase))
                return 3;

            try
            {
                using var proc = Process.GetProcessById(p.Pid);
                if (proc.MainWindowHandle != IntPtr.Zero && !string.IsNullOrWhiteSpace(proc.MainWindowTitle))
                    return 1;
            }
            catch { }

            return 2;
        }

        private void RenderGrid()
        {
            string kw = _txtSearch.Text.Trim().ToLower();
            IEnumerable<ScientificProcessRow> q = _allRows;

            if (_filterCategory > 0)
                q = q.Where(x => x.Category == _filterCategory);

            if (!string.IsNullOrEmpty(kw))
                q = q.Where(x => x.Name.ToLower().Contains(kw) || x.Pid.ToString().Contains(kw));

            List<ScientificProcessRow> finalRows;

            if (_treeMode && string.IsNullOrEmpty(kw) && _filterCategory == 0)
            {
                finalRows = BuildHierarchicalTree(_allRows);
            }
            else
            {
                q = _sortCol switch
                {
                    "DisplayName" => _sortAsc ? q.OrderBy(x => x.Name).ThenBy(x => x.Pid) : q.OrderByDescending(x => x.Name).ThenBy(x => x.Pid),
                    "Pid" => _sortAsc ? q.OrderBy(x => x.Pid) : q.OrderByDescending(x => x.Pid),
                    "RamMB" => _sortAsc ? q.OrderBy(x => x.RamMB).ThenBy(x => x.Name) : q.OrderByDescending(x => x.RamMB).ThenBy(x => x.Name),
                    "DiskKBs" => _sortAsc ? q.OrderBy(x => x.DiskKBs).ThenByDescending(x => x.Cpu) : q.OrderByDescending(x => x.DiskKBs).ThenByDescending(x => x.Cpu),
                    "PowerImpact" => _sortAsc ? q.OrderBy(x => x.Cpu + x.DiskKBs / 500.0) : q.OrderByDescending(x => x.Cpu + x.DiskKBs / 500.0),
                    _ => _sortAsc ? q.OrderBy(x => x.Cpu).ThenBy(x => x.RamMB) : q.OrderByDescending(x => x.Cpu).ThenByDescending(x => x.RamMB)
                };
                finalRows = q.ToList();
                foreach (var r in finalRows) r.DisplayName = r.Name;
            }

            int scrollIdx = _dgv.FirstDisplayedScrollingRowIndex;
            _dgv.SuspendLayout();
            if (_binding.Count != finalRows.Count)
                _dgv.ClearSelection();

            while (_binding.Count > finalRows.Count) _binding.RemoveAt(_binding.Count - 1);
            for (int i = 0; i < finalRows.Count; i++)
            {
                if (i < _binding.Count) _binding[i] = finalRows[i];
                else _binding.Add(finalRows[i]);
            }
            _dgv.ResumeLayout();

            if (scrollIdx >= 0 && scrollIdx < _dgv.Rows.Count)
                _dgv.FirstDisplayedScrollingRowIndex = scrollIdx;

            if (_selectedPid > 0)
            {
                foreach (DataGridViewRow r in _dgv.Rows)
                {
                    if (r.DataBoundItem is ScientificProcessRow sr && sr.Pid == _selectedPid)
                    {
                        r.Selected = true;
                        break;
                    }
                }
            }
        }

        private static List<ScientificProcessRow> BuildHierarchicalTree(List<ScientificProcessRow> rows)
        {
            var result = new List<ScientificProcessRow>(rows.Count);
            var byPid = rows.ToDictionary(x => x.Pid);
            var childrenMap = rows.GroupBy(x => x.ParentPid).ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.Cpu).ToList());
            var visited = new HashSet<int>();

            void Traverse(ScientificProcessRow node, int depth)
            {
                if (!visited.Add(node.Pid)) return;
                string prefix = depth == 0 ? "" : new string(' ', depth * 3) + "└─ ";
                node.DisplayName = prefix + node.Name;
                result.Add(node);

                if (childrenMap.TryGetValue(node.Pid, out var kids))
                {
                    foreach (var k in kids)
                        Traverse(k, Math.Min(depth + 1, 5));
                }
            }

            var roots = rows
                .Where(x => x.ParentPid <= 0 || !byPid.ContainsKey(x.ParentPid) || x.ParentPid == x.Pid)
                .OrderByDescending(x => x.Cpu)
                .ThenByDescending(x => x.RamMB);

            foreach (var r in roots) Traverse(r, 0);
            foreach (var r in rows.Where(x => !visited.Contains(x.Pid))) Traverse(r, 0);

            return result;
        }

        private void OnCellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= _binding.Count || e.ColumnIndex < 0 || e.ColumnIndex >= _dgv.Columns.Count) return;
            var p = ThemeManager.CurrentPalette;
            var item = _binding[e.RowIndex];
            bool isSelected = (e.State & DataGridViewElementStates.Selected) != 0;
            e.Graphics!.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            if (e.ColumnIndex is 3 or 4 or 5)
            {
                e.PaintBackground(e.CellBounds, true);
                double ratio = 0;
                string text = "";
                Color barColor = p.AccentBlue;

                if (e.ColumnIndex == 3)
                {
                    ratio = Math.Clamp(item.Cpu / 100.0, 0, 1);
                    text = $"{item.Cpu:0.0} %";
                    barColor = item.Cpu >= 50 ? p.AccentRed : (item.Cpu >= 20 ? p.AccentOrange : p.AccentBlue);
                }
                else if (e.ColumnIndex == 4)
                {
                    ratio = Math.Clamp(item.RamMB / 2048.0, 0, 1);
                    text = item.RamMB >= 1024 ? $"{item.RamMB / 1024.0:0.00} GB" : $"{item.RamMB:0.0} MB";
                    barColor = item.RamMB >= 1500 ? p.AccentOrange : p.AccentGreen;
                }
                else
                {
                    ratio = Math.Clamp(item.DiskKBs / 10240.0, 0, 1);
                    text = item.DiskKBs >= 1024 ? $"{item.DiskKBs / 1024.0:0.0} MB/s" : $"{item.DiskKBs:0.0} KB/s";
                    barColor = ApplePurple;
                }

                int pad = 10;
                int trackW = e.CellBounds.Width - pad * 2;
                int trackY = e.CellBounds.Bottom - 6;

                Color trackCol = isSelected
                    ? Color.FromArgb(90, 255, 255, 255)
                    : (p.IsDark ? Color.FromArgb(46, 50, 62) : Color.FromArgb(215, 222, 234));
                using (SolidBrush track = new SolidBrush(trackCol))
                    e.Graphics.FillRectangle(track, e.CellBounds.X + pad, trackY, trackW, 3);

                int fillW = (int)(trackW * ratio);
                if (fillW > 0)
                {
                    using SolidBrush fill = new SolidBrush(isSelected ? Color.White : barColor);
                    e.Graphics.FillRectangle(fill, e.CellBounds.X + pad, trackY, fillW, 3);
                }

                Color txtColor = isSelected ? Color.White : (e.ColumnIndex == 5 && item.DiskKBs == 0 ? p.TextSub : p.TextMain);
                Rectangle textRect = new Rectangle(e.CellBounds.X + pad, e.CellBounds.Y + 2, trackW, e.CellBounds.Height - 9);
                TextRenderer.DrawText(e.Graphics, text, e.ColumnIndex == 5 ? FontNumber : FontNumberBold, textRect, txtColor, TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
                e.Handled = true;
            }
            else if (e.ColumnIndex == 6)
            {
                e.PaintBackground(e.CellBounds, true);
                Color badgeColor = item.PowerImpact switch
                {
                    "Rất cao" => p.AccentRed,
                    "Cao" => p.AccentOrange,
                    "Trung bình" => p.AccentBlue,
                    _ => p.AccentGreen
                };

                Rectangle pill = new Rectangle(e.CellBounds.X + 14, e.CellBounds.Y + 8, e.CellBounds.Width - 28, e.CellBounds.Height - 16);
                using (SolidBrush b = new SolidBrush(isSelected ? Color.FromArgb(60, 255, 255, 255) : Color.FromArgb(32, badgeColor)))
                    e.Graphics.FillRectangle(b, pill);

                TextRenderer.DrawText(e.Graphics, item.PowerImpact, GoogleFonts.Sans(8f, FontStyle.Bold), pill, isSelected ? Color.White : badgeColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                e.Handled = true;
            }
        }

        private void UpdateInspector()
        {
            if (_dgv.SelectedRows.Count == 0 || _dgv.SelectedRows[0].DataBoundItem is not ScientificProcessRow sr) return;

            _selectedPid = sr.Pid;
            _picIcon.Image = sr.Icon;
            _lblName.Text = sr.Name;
            _tip.SetToolTip(_lblName, sr.Name);

            string arch = GetProcessArchitecture(sr.Pid);
            string catName = sr.Category == 1 ? "Ứng dụng" : (sr.Category == 2 ? "Tiến trình nền" : "Hệ thống");
            _lblMetaBadge.Text = $"PID: {sr.Pid} • {arch} • {catName}";
            _tip.SetToolTip(_lblMetaBadge, _lblMetaBadge.Text);

            _lblCpu.Text = $"{sr.Cpu:0.0} %";
            _lblRam.Text = sr.RamMB >= 1024 ? $"{sr.RamMB / 1024.0:0.00} GB" : $"{sr.RamMB:0.0} MB";
            _lblDisk.Text = sr.DiskKBs >= 1024 ? $"{sr.DiskKBs / 1024.0:0.0} MB/s" : $"{sr.DiskKBs:0.0} KB/s";
            _lblParent.Text = sr.ParentDisplay;
            _tip.SetToolTip(_lblParent, sr.ParentDisplay);
            _lblThreads.Text = $"{sr.Threads} luồng";
            _lblUptime.Text = sr.Uptime;
            _txtExePath.Text = sr.FilePath;

            _updatingPriorityUi = true;
            int idx = _cboPriority.Items.IndexOf(sr.Priority);
            if (idx >= 0) _cboPriority.SelectedIndex = idx;
            _updatingPriorityUi = false;

            if (_cpuHistory.TryGetValue(sr.Pid, out var cq) && _ramHistory.TryGetValue(sr.Pid, out var rq))
                _dualChart.SetSeries(cq.ToArray(), rq.ToArray());
        }

        private static string GetProcessArchitecture(int pid)
        {
            try
            {
                using var p = Process.GetProcessById(pid);
                if (IsWow64Process(p.Handle, out bool isWow64))
                    return isWow64 ? "32-bit (x86)" : "64-bit (x64)";
            }
            catch { }
            return "x64 / System";
        }

        private void OnPriorityChanged(object? sender, EventArgs e)
        {
            if (_updatingPriorityUi || _selectedPid <= 4 || _cboPriority.SelectedItem == null) return;
            string chosen = _cboPriority.SelectedItem.ToString()!;
            try
            {
                using var p = Process.GetProcessById(_selectedPid);
                p.PriorityClass = Enum.Parse<ProcessPriorityClass>(chosen);
                RequestImmediateRefresh?.Invoke();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Không thể đổi mức ưu tiên: {ex.Message}", "TASk", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void KillProcess(bool entireTree)
        {
            var target = _allRows.FirstOrDefault(x => x.Pid == _selectedPid);
            if (target == null) return;

            string msg = entireTree
                ? $"Thoát toàn bộ nhánh tiến trình '{target.Name}' (PID: {target.Pid}) và mọi tiến trình con?"
                : $"Thoát tiến trình '{target.Name}' (PID: {target.Pid})?";

            if (MessageBox.Show(msg, "TASk", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;

            try
            {
                using var p = Process.GetProcessById(target.Pid);
                p.Kill(entireProcessTree: entireTree);
                RequestImmediateRefresh?.Invoke();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Không có quyền truy cập", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OpenProcessFolder()
        {
            var target = _allRows.FirstOrDefault(x => x.Pid == _selectedPid);
            if (target != null && File.Exists(target.FilePath))
                Process.Start("explorer.exe", $"/select,\"{target.FilePath}\"");
        }
    }

    public class ScientificProcessRow
    {
        public int Pid { get; set; }
        public int ParentPid { get; set; }
        public string ParentDisplay { get; set; } = "";
        public string Name { get; set; } = "";
        public string DisplayName { get; set; } = "";
        public Image? Icon { get; set; }
        public double Cpu { get; set; }
        public double RamMB { get; set; }
        public double DiskKBs { get; set; }
        public int Threads { get; set; }
        public string Priority { get; set; } = "";
        public string Uptime { get; set; } = "";
        public string FilePath { get; set; } = "";
        public int Category { get; set; }
        public string PowerImpact { get; set; } = "Thấp";
    }

    public class DualMetricChartBox : Control
    {
        private float[] _cpu = Array.Empty<float>();
        private float[] _ram = Array.Empty<float>();

        public DualMetricChartBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        public void SetSeries(float[] cpu, float[] ram)
        {
            _cpu = cpu;
            _ram = ram;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var p = ThemeManager.CurrentPalette;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            TextRenderer.DrawText(g, "● CPU (%)", GoogleFonts.Sans(8f, FontStyle.Bold), new Point(4, 2), p.AccentBlue);
            TextRenderer.DrawText(g, "● RAM (MB)", GoogleFonts.Sans(8f, FontStyle.Bold), new Point(82, 2), p.AccentGreen);

            Rectangle plot = new Rectangle(4, 20, Width - 8, Height - 24);
            using (SolidBrush bg = new SolidBrush(p.PlotBg))
                g.FillRectangle(bg, plot);

            using (Pen grid = new Pen(p.GridLine, 1) { DashStyle = DashStyle.Dash })
            {
                g.DrawLine(grid, plot.Left, plot.Top + plot.Height / 2, plot.Right, plot.Top + plot.Height / 2);
                g.DrawLine(grid, plot.Left + plot.Width / 2, plot.Top, plot.Left + plot.Width / 2, plot.Bottom);
            }

            if (_cpu.Length > 1)
            {
                float maxCpu = Math.Max(25f, _cpu.Max() * 1.2f);
                DrawCurve(g, plot, _cpu, maxCpu, p.AccentBlue, fillArea: true);
            }
            if (_ram.Length > 1)
            {
                float maxRam = Math.Max(100f, _ram.Max() * 1.15f);
                DrawCurve(g, plot, _ram, maxRam, p.AccentGreen, fillArea: false);
            }

            using Pen bd = new Pen(p.StrokeColor, 1);
            g.DrawRectangle(bd, plot);
        }

        private static void DrawCurve(Graphics g, Rectangle plot, float[] vals, float maxScale, Color color, bool fillArea)
        {
            PointF[] pts = new PointF[vals.Length];
            float dx = (float)plot.Width / (vals.Length - 1);
            for (int i = 0; i < vals.Length; i++)
                pts[i] = new PointF(plot.Left + i * dx, plot.Bottom - Math.Clamp(vals[i] / maxScale, 0f, 1f) * plot.Height);

            if (fillArea)
            {
                using GraphicsPath area = new GraphicsPath();
                area.AddLines(pts);
                area.AddLine(pts[^1].X, plot.Bottom, pts[0].X, plot.Bottom);
                area.CloseFigure();
                using SolidBrush fb = new SolidBrush(Color.FromArgb(45, color));
                g.FillPath(fb, area);
            }

            using Pen pen = new Pen(color, 1.8f);
            g.DrawLines(pen, pts);
        }
    }
}