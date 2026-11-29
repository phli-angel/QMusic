using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using QMusic.Wpf.ViewModels;

namespace QMusic.Wpf.Controls;

public partial class BannerCarousel : UserControl
{
    private readonly DispatcherTimer _autoPlayTimer;
    private IReadOnlyList<HomeBanner> _items = [];
    private bool _normalizingIndex;

    public BannerCarousel()
    {
        InitializeComponent();
        _autoPlayTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(6)
        };
        _autoPlayTimer.Tick += (_, _) => Advance(1);
    }

    public static readonly DependencyProperty ItemsSourceProperty =
        DependencyProperty.Register(
            nameof(ItemsSource),
            typeof(IEnumerable<HomeBanner>),
            typeof(BannerCarousel),
            new PropertyMetadata(null, OnItemsSourceChanged));

    public static readonly DependencyProperty OpenCommandProperty =
        DependencyProperty.Register(
            nameof(OpenCommand),
            typeof(ICommand),
            typeof(BannerCarousel),
            new PropertyMetadata(null));

    public static readonly DependencyProperty SelectedIndexProperty =
        DependencyProperty.Register(
            nameof(SelectedIndex),
            typeof(int),
            typeof(BannerCarousel),
            new FrameworkPropertyMetadata(
                0,
                FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                OnSelectedIndexChanged));

    private static readonly DependencyPropertyKey SelectedBannerPropertyKey =
        DependencyProperty.RegisterReadOnly(
            nameof(SelectedBanner),
            typeof(HomeBanner),
            typeof(BannerCarousel),
            new PropertyMetadata(null));

    public static readonly DependencyProperty SelectedBannerProperty =
        SelectedBannerPropertyKey.DependencyProperty;

    public IEnumerable<HomeBanner>? ItemsSource
    {
        get => (IEnumerable<HomeBanner>?)GetValue(ItemsSourceProperty);
        set => SetValue(ItemsSourceProperty, value);
    }

    public ICommand? OpenCommand
    {
        get => (ICommand?)GetValue(OpenCommandProperty);
        set => SetValue(OpenCommandProperty, value);
    }

    public int SelectedIndex
    {
        get => (int)GetValue(SelectedIndexProperty);
        set => SetValue(SelectedIndexProperty, value);
    }

    public HomeBanner? SelectedBanner =>
        (HomeBanner?)GetValue(SelectedBannerProperty);

    private static void OnItemsSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not BannerCarousel carousel)
        {
            return;
        }

        carousel._items = e.NewValue is IEnumerable<HomeBanner> items
            ? items.ToArray()
            : [];

        carousel._normalizingIndex = true;
        carousel.SelectedIndex = carousel._items.Count > 0 ? 0 : -1;
        carousel._normalizingIndex = false;
        carousel.UpdateSelectedBanner();
        carousel.RestartAutoPlay();
    }

    private static void OnSelectedIndexChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not BannerCarousel carousel)
        {
            return;
        }

        var index = (int)e.NewValue;
        if (carousel._items.Count > 0 && (index < 0 || index >= carousel._items.Count))
        {
            index = Math.Clamp(index, 0, carousel._items.Count - 1);
            if (!carousel._normalizingIndex)
            {
                carousel._normalizingIndex = true;
                carousel.SelectedIndex = index;
                carousel._normalizingIndex = false;
            }
        }

        carousel.UpdateSelectedBanner();
        carousel.AnimateContent();
        carousel.RestartAutoPlay();
    }

    private void UpdateSelectedBanner()
    {
        var banner = SelectedIndex >= 0 && SelectedIndex < _items.Count
            ? _items[SelectedIndex]
            : null;
        SetValue(SelectedBannerPropertyKey, banner);
    }

    private void Advance(int direction)
    {
        if (_items.Count <= 1)
        {
            return;
        }

        SelectedIndex = (SelectedIndex + direction + _items.Count) % _items.Count;
    }

    private void AnimateContent()
    {
        if (!IsLoaded)
        {
            return;
        }

        HeroContent.BeginAnimation(
            OpacityProperty,
            new DoubleAnimation(0.15, 1, TimeSpan.FromMilliseconds(420))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            });

        ContentTranslate.BeginAnimation(
            System.Windows.Media.TranslateTransform.XProperty,
            new DoubleAnimation(18, 0, TimeSpan.FromMilliseconds(460))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            });
    }

    private void RestartAutoPlay()
    {
        _autoPlayTimer.Stop();
        if (IsLoaded && !IsMouseOver && _items.Count > 1)
        {
            _autoPlayTimer.Start();
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs e) => RestartAutoPlay();

    private void OnUnloaded(object sender, RoutedEventArgs e) => _autoPlayTimer.Stop();

    private void OnMouseEnter(object sender, MouseEventArgs e) => _autoPlayTimer.Stop();

    private void OnMouseLeave(object sender, MouseEventArgs e) => RestartAutoPlay();

    private void Previous_Click(object sender, RoutedEventArgs e)
    {
        Advance(-1);
        e.Handled = true;
    }

    private void Next_Click(object sender, RoutedEventArgs e)
    {
        Advance(1);
        e.Handled = true;
    }
}