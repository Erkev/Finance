using ExpenseTracker;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using Microsoft.EntityFrameworkCore;
using SkiaSharp;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace ExpenseTracker;

public partial class MainWindow : Window, INotifyPropertyChanged
{
    private readonly AppDb _db = new();

    public ObservableCollection<Transaction> Transactions { get; } = new();
    public ObservableCollection<Category> Categories { get; } = new();

    private DateTime? _fromDate;
    public DateTime? FromDate { get => _fromDate; set { _fromDate = value; OnProp(); ReloadTransactions(); } }

    private DateTime? _toDate;
    public DateTime? ToDate { get => _toDate; set { _toDate = value; OnProp(); ReloadTransactions(); } }

    private Category _filterCategory;
    public Category FilterCategory { get => _filterCategory; set { _filterCategory = value; OnProp(); ReloadTransactions(); } }

    private int _filterType;
    public int FilterType { get => _filterType; set { _filterType = value; OnProp(); ReloadTransactions(); } }

    private string _search = "";
    public string Search { get => _search; set { _search = value; OnProp(); ReloadTransactions(); } }

    public string NewAmount { get; set; }
    public DateTime NewDate { get; set; } = DateTime.Today;
    public string NewComment { get; set; } = "";
    public bool NewIsExpense { get; set; } = true;
    public Category NewCategory { get; set; }
    public Section NewSection { get; set; }

    private Category _selectedCategory;
    public Category SelectedCategory
    {
        get => _selectedCategory;
        set { _selectedCategory = value; OnProp(); }
    }
    public string NewCategoryName { get; set; }
    public bool NewCategoryIsExpense { get; set; } = true;
    public string NewSectionName { get; set; }

    public ObservableCollection<ISeries> PieSeries { get; } = new();
    public ObservableCollection<ISeries> BarSeries { get; } = new();
    public ObservableCollection<ISeries> LineSeries { get; } = new();
    public ObservableCollection<Axis> BarXAxes { get; } = new();
    public ObservableCollection<Axis> BarYAxes { get; } = new();
    public ObservableCollection<Axis> LineXAxes { get; } = new();
    public ObservableCollection<Axis> LineYAxes { get; } = new();

    public ICommand AddCommand { get; }
    public ICommand AddCategoryCommand { get; }
    public ICommand AddSectionCommand { get; }
    public ICommand DeleteSectionCommand { get; }
    public ICommand RefreshCommand { get; }

    public MainWindow()
    {
        InitializeComponent();
        DataContext = this;

        _db.Database.EnsureCreated();

        AddCommand = new Cmd(_ => AddTransaction());
        AddCategoryCommand = new Cmd(_ => AddCategory());
        AddSectionCommand = new Cmd(_ => AddSection());
        DeleteSectionCommand = new Cmd(p => DeleteSection(p as Section));
        RefreshCommand = new Cmd(_ => ReloadTransactions());

        LoadCategories();
        ReloadTransactions();
    }

    private void LoadCategories()
    {
        Categories.Clear();
        foreach (var c in _db.Categories.Include(x => x.Sections).ToList())
            Categories.Add(c);
    }

    private void ReloadTransactions()
    {
        var q = _db.Transactions
            .Include(t => t.Category).Include(t => t.Section)
            .AsQueryable();

        if (FromDate.HasValue) q = q.Where(t => t.Date >= FromDate.Value.Date);
        if (ToDate.HasValue) q = q.Where(t => t.Date <= ToDate.Value.Date);
        if (FilterCategory != null) q = q.Where(t => t.CategoryId == FilterCategory.Id);
        if (FilterType == 1) q = q.Where(t => !t.IsExpense);
        if (FilterType == 2) q = q.Where(t => t.IsExpense);
        if (!string.IsNullOrWhiteSpace(Search))
            q = q.Where(t => t.Comment.Contains(Search));

        var list = q.OrderByDescending(t => t.Date).ToList();

        Transactions.Clear();
        foreach (var t in list) Transactions.Add(t);

        BuildCharts(list);
    }

    private void AddTransaction()
    {
        if (!decimal.TryParse(NewAmount, out var amount) || amount <= 0) return;
        if (NewCategory == null) return;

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
        NewAmount = ""; NewComment = "";
        OnProp(nameof(NewAmount)); OnProp(nameof(NewComment));
        ReloadTransactions();
    }

    private void AddCategory()
    {
        if (string.IsNullOrWhiteSpace(NewCategoryName)) return;
        if (_db.Categories.Count() >= 10)
        {
            MessageBox.Show("Не более 10 категорий!");
            return;
        }
        _db.Categories.Add(new Category { Name = NewCategoryName, IsExpense = NewCategoryIsExpense });
        _db.SaveChanges();
        NewCategoryName = ""; OnProp(nameof(NewCategoryName));
        LoadCategories();
    }

    private void AddSection()
    {
        if (SelectedCategory == null || string.IsNullOrWhiteSpace(NewSectionName)) return;
        _db.Sections.Add(new Section { Name = NewSectionName, CategoryId = SelectedCategory.Id });
        _db.SaveChanges();
        NewSectionName = ""; OnProp(nameof(NewSectionName));

        var updated = _db.Categories.Include(c => c.Sections).First(c => c.Id == SelectedCategory.Id);
        Categories.Remove(SelectedCategory);
        Categories.Add(updated);
        SelectedCategory = updated;
    }

    private void DeleteSection(Section s)
    {
        if (s == null) return;
        _db.Sections.Remove(_db.Sections.Find(s.Id));
        _db.SaveChanges();
        var updated = _db.Categories.Include(c => c.Sections).First(c => c.Id == SelectedCategory.Id);
        Categories.Remove(SelectedCategory);
        Categories.Add(updated);
        SelectedCategory = updated;
    }

    private void BuildCharts(List<Transaction> list)
    {

        PieSeries.Clear();
        var bySection = list
            .Where(t => t.IsExpense && t.Section != null)
            .GroupBy(t => t.Section.Name)
            .Select(g => new { Name = g.Key, Sum = g.Sum(x => x.Amount) })
            .OrderByDescending(x => x.Sum)
            .ToList();

        foreach (var g in bySection)
            PieSeries.Add(new PieSeries<decimal>
            {
                Name = $"{g.Name} ({g.Sum:N0} ₽)",
                Values = new[] { g.Sum }
            });

        BarSeries.Clear(); BarXAxes.Clear(); BarYAxes.Clear();
        var months = list
            .GroupBy(t => new DateTime(t.Date.Year, t.Date.Month, 1))
            .OrderBy(g => g.Key).ToList();

        BarSeries.Add(new ColumnSeries<double>
        {
            Name = "Доходы",
            Values = months.Select(m => (double)m.Where(t => !t.IsExpense).Sum(t => t.Amount)).ToArray(),
            Fill = new SolidColorPaint(SKColors.SeaGreen)
        });
        BarSeries.Add(new ColumnSeries<double>
        {
            Name = "Расходы",
            Values = months.Select(m => (double)m.Where(t => t.IsExpense).Sum(t => t.Amount)).ToArray(),
            Fill = new SolidColorPaint(SKColors.IndianRed)
        });
        BarXAxes.Add(new Axis { Labels = months.Select(m => m.Key.ToString("MM.yy")).ToList() });
        BarYAxes.Add(new Axis { Labeler = v => v.ToString("N0") });

        LineSeries.Clear(); LineXAxes.Clear(); LineYAxes.Clear();
        decimal run = 0;
        var bal = new List<double>();
        foreach (var m in months)
        {
            run += m.Where(t => !t.IsExpense).Sum(t => t.Amount)
                 - m.Where(t => t.IsExpense).Sum(t => t.Amount);
            bal.Add((double)run);
        }
        LineSeries.Add(new LineSeries<double>
        {
            Name = "Баланс",
            Values = bal,
            Fill = null,
            Stroke = new SolidColorPaint(SKColors.DodgerBlue, 3)
        });
        LineXAxes.Add(new Axis { Labels = months.Select(m => m.Key.ToString("MM.yy")).ToList() });
        LineYAxes.Add(new Axis { Labeler = v => v.ToString("N0") });
    }

    public event PropertyChangedEventHandler PropertyChanged;
    private void OnProp([CallerMemberName] string n = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
}

public class Cmd : ICommand
{
    private readonly Action<object> _a;
    public Cmd(Action<object> a) => _a = a;
    public bool CanExecute(object p) => true;
    public void Execute(object p) => _a(p);
    public event EventHandler CanExecuteChanged;
}