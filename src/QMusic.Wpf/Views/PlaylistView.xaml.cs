using System.Windows;
using System.Windows.Controls;

namespace QMusic.Wpf.Views;

public partial class PlaylistView : UserControl
{
    public PlaylistView()
    {
        InitializeComponent();
    }

    private void LocateCurrent_Click(object sender, RoutedEventArgs e)
    {
        TrackList.LocateCurrentSong();
    }
}