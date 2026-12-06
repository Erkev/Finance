using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using Microsoft.EntityFrameworkCore;
using SkiaSharp;

namespace Finance;

public class MainViewModel : INotifyPropertyChanged
{
    private readonly AppDb _db = new();

    public ObservableCollection<Transaction> Transactions { get; } = new();
    public ObservableCollection<Category> Categories { get; } = new();

    // --- Фильтры ---
    private DateTime? _fromDate;
    public DateTime? FromDate { get => _fromDate; set { _fromDate = value; OnProp(); LoadData(); } }

    private DateTime? _toDate;
    public DateTime? ToDate { get => _toDate; set { _toDate = value; OnProp(); LoadData(); } }

    // --- Форма добавления операции ---
    private string _newAmount = "";
    public string NewAmount { get => _newAmount; set { _newAmount = value; OnProp(); } }

    private DateTime _newDate = DateTime.Today;
    public DateTime NewDate { get => _newDate; set { _newDate = value; OnProp(); } }

    private bool _newIsExpense = true;
    public bool NewIsExpense { get => _newIsExpense; set { _newIsExpense = value; OnProp(); } }

    private string _newComment = "";
    public string NewComment { get => _newComment; set { _newComment = value; OnProp(); } }

    private Category? _newCategory;
    public Category? NewCategory { get => _newCategory; set { _newCategory = value; OnProp(); } }

    private Section? _newSection;
    public Section? NewSection { get => _newSection; set { _newSection = value; OnProp(); } }

    // --- Вкладка Категории ---
    private string _newCatName = "";
    public string NewCategoryName { get => _newCatName; set { _newCatName = value; OnProp(); } }

    private Category? _selectedCat;
    public Category? SelectedCategory
    {
        get => _selectedCat;
        set
        {
            _selectedCat = value;
            OnProp();
            OnProp(nameof(SelectedCategory));
        }
    }

    private Section? _selectedSection;
    public Section? SelectedSection { get => _selectedSection; set { _selectedSection = value; OnProp(); } }

    private string _newSecName = "";
    public string NewSectionName { get => _newSecName; set { _newSecName = value; OnProp(); } }

    // --- Диаграммы ---
    public ObservableCollection<ISeries> PieSeries { get; } = new();
    public ObservableCollection<ISeries> BarSeries { get; } = new();
    public ObservableCollection<ISeries> LineSeries { get; } = new();
    public ObservableCollection<Axis> BarXAxes { get; } = new();
    public ObservableCollection<Axis> BarYAxes { get; } = new();
    public ObservableCollection<Axis> LineXAxes { get; } = new();
    public ObservableCollection<Axis> LineYAxes { get; } = new();

    // --- Команды ---
    public ICommand AddTransactionCommand { get; }
    public ICommand AddCategoryCommand { get; }
    public ICommand AddSectionCommand { get; }

    public ICommand DeleteTransactionCommand { get; }
    public ICommand DeleteCategoryCommand { get; }
    public ICommand DeleteSectionCommand { get; }

    public MainViewModel()
    {
        // Включаем темную тему для графиков
        LiveCharts.Configure(config => config.AddDarkTheme());
        _db.Database.EnsureCreated();

        AddTransactionCommand = new RelayCommand(_ => AddTransaction());
        AddCategoryCommand = new RelayCommand(_ => AddCategory());
        AddSectionCommand = new RelayCommand(_ => AddSection());

        DeleteTransactionCommand = new RelayCommand(DeleteTransaction);
        DeleteCategoryCommand = new RelayCommand(DeleteCategory);
        DeleteSectionCommand = new RelayCommand(DeleteSection);

        LoadCategories();
        LoadData();
    }

    public void LoadCategories()
    {
        Categories.Clear();
        var list = _db.Categories.Include(x => x.Sections).ToList();
        foreach (var c in list) Categories.Add(c);
    }

    public void LoadData()
    {
        var q = _db.Transactions.Include(t => t.Category).Include(t => t.Section).AsQueryable();

        if (FromDate.HasValue) q = q.Where(t => t.Date >= FromDate.Value.Date);
        if (ToDate.HasValue) q = q.Where(t => t.Date <= ToDate.Value.Date);

        var list = q.OrderByDescending(t => t.Date).ToList();

        Transactions.Clear();
        foreach (var t in list) Transactions.Add(t);

        UpdateCharts(list);
    }

    private void AddTransaction()
    {
        if (!decimal.TryParse(NewAmount, out var amount) || amount <= 0 || NewCategory == null) return;

        _db.Transactions.Add(new Transaction
        {
            Amount = amount,
            Date = NewDate,
            Comment = NewComment ?? "",
            IsExpense = NewIsExpense,
            CategoryId = NewCategory.Id,
            SectionId = NewSection?.Id
        });
        _db.SaveChanges();

        NewAmount = "";
        NewComment = "";
        OnProp(nameof(NewAmount));
        OnProp(nameof(NewComment));
        LoadData();
    }

    private void AddCategory()
    {
        if (string.IsNullOrWhiteSpace(NewCategoryName)) return;
        if (_db.Categories.Count() >= 10)
        {
            MessageBox.Show("Достигнут лимит в 10 категорий!", "Внимание", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _db.Categories.Add(new Category { Name = NewCategoryName });
        _db.SaveChanges();

        NewCategoryName = "";
        OnProp(nameof(NewCategoryName));
        LoadCategories();
    }

    private void AddSection()
    {
        if (SelectedCategory == null || string.IsNullOrWhiteSpace(NewSectionName)) return;

        int catId = SelectedCategory.Id;
        _db.Sections.Add(new Section { Name = NewSectionName, CategoryId = catId });
        _db.SaveChanges();

        NewSectionName = "";
        OnProp(nameof(NewSectionName));
        LoadCategories();
        SelectedCategory = Categories.FirstOrDefault(c => c.Id == catId);
    }

    private void DeleteTransaction(object? parameter)
    {
        if (parameter is Transaction t)
        {
            _db.Transactions.Remove(t);
            _db.SaveChanges();
            LoadData();
        }
    }

    private void DeleteCategory(object? parameter)
    {
        if (parameter is Category c)
        {
            if (MessageBox.Show($"Удалить категорию '{c.Name}' и все её операции?", "Внимание", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                _db.Categories.Remove(c);
                _db.SaveChanges();
                LoadCategories();
                LoadData();
            }
        }
    }

    private void DeleteSection(object? parameter)
    {
        if (parameter is Section s)
        {
            _db.Sections.Remove(s);
            _db.SaveChanges();
            int catId = s.CategoryId;
            LoadCategories();
            SelectedCategory = Categories.FirstOrDefault(c => c.Id == catId);
        }
    }

    private void UpdateCharts(List<Transaction> list)
    {
        // 1. Круговая (Расходы по категориям) - оставляем без изменений
        PieSeries.Clear();
        var pieData = list.Where(t => t.IsExpense).GroupBy(t => t.Category.Name)
                          .Select(g => new { Name = g.Key, Sum = (double)g.Sum(x => x.Amount) });

        foreach (var p in pieData)
        {
            PieSeries.Add(new PieSeries<double>
            {
                Name = $"{p.Name} ({p.Sum:N0} ₽)",
                Values = new[] { p.Sum },
                DataLabelsPaint = new SolidColorPaint(SKColors.White),
                DataLabelsPosition = LiveChartsCore.Measure.PolarLabelsPosition.Middle
            });
        }

        // 2. Столбчатая (Доходы/Расходы ПО ДНЯМ)
        BarSeries.Clear(); BarXAxes.Clear(); BarYAxes.Clear();

        var days = list.GroupBy(t => t.Date.Date).OrderBy(g => g.Key).ToList();

        BarSeries.Add(new ColumnSeries<double>
        {
            Name = "Доходы",
            Values = days.Select(m => (double)m.Where(t => !t.IsExpense).Sum(t => t.Amount)).ToArray(),
            Fill = new SolidColorPaint(SKColors.MediumSeaGreen)
        });
        BarSeries.Add(new ColumnSeries<double>
        {
            Name = "Расходы",
            Values = days.Select(m => (double)m.Where(t => t.IsExpense).Sum(t => t.Amount)).ToArray(),
            Fill = new SolidColorPaint(SKColors.IndianRed)
        });

        BarXAxes.Add(new Axis
        {
            Labels = days.Select(m => m.Key.ToString("dd.MM")).ToList(),
            LabelsPaint = new SolidColorPaint(SKColors.White),
            SeparatorsPaint = new SolidColorPaint(SKColors.LightGray.WithAlpha(30))
        });
        BarYAxes.Add(new Axis { Labeler = v => v.ToString("N0"), LabelsPaint = new SolidColorPaint(SKColors.White) });

        // 3. Линейная (Баланс ПО ДНЯМ)
        LineSeries.Clear(); LineXAxes.Clear(); LineYAxes.Clear();
        decimal runningBalance = 0;
        var balances = new List<double>();

        foreach (var m in days)
        {
            runningBalance += m.Where(t => !t.IsExpense).Sum(t => t.Amount) - m.Where(t => t.IsExpense).Sum(t => t.Amount);
            balances.Add((double)runningBalance);
        }

        LineSeries.Add(new LineSeries<double>
        {
            Name = "Баланс",
            Values = balances,
            Fill = new SolidColorPaint(SKColors.DodgerBlue.WithAlpha(50)),
            Stroke = new SolidColorPaint(SKColors.DodgerBlue, 3),
            GeometrySize = 8
        });

        LineXAxes.Add(new Axis
        {
            Labels = days.Select(m => m.Key.ToString("dd.MM")).ToList(),
            LabelsPaint = new SolidColorPaint(SKColors.White),
            SeparatorsPaint = new SolidColorPaint(SKColors.LightGray.WithAlpha(30))
        });
        LineYAxes.Add(new Axis { Labeler = v => v.ToString("N0"), LabelsPaint = new SolidColorPaint(SKColors.White) });
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnProp([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public class RelayCommand : ICommand
{
    private readonly Action<object?> _action;
    public RelayCommand(Action<object?> action) => _action = action;
    public bool CanExecute(object? parameter) => true;
    public void Execute(object? parameter) => _action(parameter);
    public event EventHandler? CanExecuteChanged { add { } remove { } }
}