using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace ClaudePet;

// The speech bubble above the pet: a text box to give it a command, and its replies. While the box
// is open it's a chat: what you type and what the pet says pile up (scrolling, selectable) and nothing
// times out, until you close it (×, Esc). Closing it forgets the chat.
public partial class TalkWindow : Window
{
    private const string Hello = "what next?";

    private readonly DispatcherTimer _hide = new();
    private Window? _anchor;

    public event Action<string>? CommandEntered;
    public event Action? Dismissed;   // closed without an answer (×, Esc, Alt+F4, or the pet switched off)

    public TalkWindow()
    {
        InitializeComponent();
        ReplyScroll.MaxHeight = SystemParameters.WorkArea.Height * 0.55;
        _hide.Tick += (_, _) => { _hide.Stop(); Hide(); };
        MouseEnter += (_, _) => _hide.Stop();   // reading or scrolling it: it stays
        MouseLeave += (_, _) =>
        {
            if (IsVisible && !IsChatOpen)
            {
                _hide.Interval = TimeSpan.FromSeconds(3);
                _hide.Start();
            }
        };
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)   // from the input or a message being copied
                CloseChat();
        };
        // A text box eats the mouse wheel even with nothing to scroll: the chat scrolls first.
        ReplyScroll.PreviewMouseWheel += (_, e) =>
        {
            ReplyScroll.ScrollToVerticalOffset(ReplyScroll.VerticalOffset - e.Delta * 0.4);
            e.Handled = true;
        };
    }

    // Open until closed: what's said joins the chat instead of replacing it, and nothing times out.
    // Stepping aside (a screenshot, the Ctrl+Alt+C menu) hides the bubble but keeps the chat.
    public bool IsChatOpen => InputRow.Visibility == Visibility.Visible;

    // Long enough to read: about 14 characters a second, from 5 seconds to a minute.
    public static double ReadingTime(string text) => Math.Clamp(text.Length / 14.0, 5, 60);

    private bool _skippable;   // Enter on an empty box answers "" (skip) instead of doing nothing

    // Opens the chat (a line still showing stays above the question), or asks inside an open one.
    public void Ask(Window anchor, string question = Hello, bool skippable = false)
    {
        _skippable = skippable;
        _hide.Stop();
        _anchor = anchor;
        var open = IsChatOpen;
        if (!open && !IsVisible)
            Clear();   // whatever it said last has timed out
        if (!open || question != Hello)   // right-clicked again while chatting: no second greeting
            Add(question);
        if (!open)
        {
            Input.Text = "";
            InputRow.Visibility = Visibility.Visible;
        }
        PlaceAtEnd();
        Activate();
        Input.Focus();
        Keyboard.Focus(Input);
    }

    public void Say(Window anchor, string text, double seconds = 4)
    {
        _anchor = anchor;
        _hide.Stop();
        if (IsChatOpen)
        {
            SetStatus("");   // the answer replaces "working…"
            Add(text);
            PlaceAtEnd();
            return;   // stays until you close it
        }
        Clear();
        Add(text);
        ReplyScroll.ScrollToHome();
        Place();
        _hide.Interval = TimeSpan.FromSeconds(seconds);
        if (!IsMouseOver)   // being read: MouseLeave starts the countdown
            _hide.Start();
    }

    // A model at work: in an open chat a passing line under the messages, otherwise said as usual.
    public void Status(Window anchor, string text, double seconds)
    {
        if (!IsChatOpen)
        {
            Say(anchor, text, seconds);
            return;
        }
        SetStatus(text);
        PlaceAtEnd();
    }

    // ×, Esc, Alt+F4, or the pet switched off: the bubble goes and the chat is forgotten.
    public void CloseChat()
    {
        InputRow.Visibility = Visibility.Collapsed;
        Hide();
        Clear();
        Dismissed?.Invoke();
    }

    // One message per line, no gap: yours after the prompt sign, dim; the pet's in plain text.
    // Read-only text boxes, so a message can be selected and copied (Ctrl+C or right-click).
    private void Add(string text, bool mine = false)
    {
        var message = new TextBox
        {
            Text = text,
            IsReadOnly = true,
            TextWrapping = TextWrapping.Wrap,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            FontFamily = Theme.Mono,
            FontSize = 12.5,
            Foreground = mine ? Theme.Dim : Theme.Text,
            SelectionBrush = Theme.Accent,
        };
        if (!mine)
        {
            Messages.Children.Add(message);
            return;
        }
        var prompt = new TextBlock { Text = "❯ ", FontFamily = Theme.Mono, FontSize = 12.5, Foreground = Theme.Accent };
        DockPanel.SetDock(prompt, Dock.Left);
        Messages.Children.Add(new DockPanel { Children = { prompt, message } });
    }

    private void SetStatus(string text)
    {
        StatusLine.Text = text;
        StatusLine.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Clear()
    {
        Messages.Children.Clear();
        SetStatus("");
    }

    // The newest message in view.
    private void PlaceAtEnd()
    {
        Place();
        ReplyScroll.ScrollToEnd();
    }

    // Keep the bubble above the pet while it walks.
    public void Follow()
    {
        if (IsVisible && _anchor != null)
            Place();
    }

    private void Place()
    {
        if (!IsVisible)
            Show();
        UpdateLayout();
        var anchor = _anchor!;
        var area = SystemParameters.VirtualScreenWidth;
        Left = Math.Clamp(anchor.Left + anchor.Width / 2 - ActualWidth / 2, SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenLeft + area - ActualWidth);
        var bottom = SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight;
        Top = Math.Max(SystemParameters.VirtualScreenTop, Math.Min(anchor.Top + anchor.Height * 0.2 - ActualHeight, bottom - ActualHeight));
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && (Input.Text.Trim().Length > 0 || _skippable))
        {
            var text = Input.Text.Trim();
            Input.Text = "";
            if (text.Length > 0)
            {
                Add(text, mine: true);
                PlaceAtEnd();
            }
            CommandEntered?.Invoke(text);
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => CloseChat();

    // The pet keeps this one bubble for life: Alt+F4 (or any WM_CLOSE) hides it instead, since a closed
    // window can never Show() again and every right-click/hotkey after would fail. App shutdown ignores Cancel.
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        e.Cancel = true;
        CloseChat();
    }
}
