using System.Windows;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Threading;

namespace ClaudePet;

// The speech bubble above the pet: a text box to give it a command, and its replies. While the box
// is open it's a chat: what you type and what the pet says pile up (scrolling) and nothing times
// out, until you click elsewhere or press Esc. Closing it forgets the chat.
public partial class TalkWindow : Window
{
    private const string Hello = "what next?";

    private readonly DispatcherTimer _hide = new();
    private Window? _anchor;

    public event Action<string>? CommandEntered;
    public event Action? Dismissed;   // closed without an answer (Esc, or clicked elsewhere)

    public TalkWindow()
    {
        InitializeComponent();
        ReplyScroll.MaxHeight = SystemParameters.WorkArea.Height * 0.55;
        _hide.Tick += (_, _) => { _hide.Stop(); Hide(); };
        MouseEnter += (_, _) => _hide.Stop();   // reading or scrolling it: it stays
        MouseLeave += (_, _) =>
        {
            if (IsVisible && InputRow.Visibility != Visibility.Visible)
            {
                _hide.Interval = TimeSpan.FromSeconds(3);
                _hide.Start();
            }
        };
        IsVisibleChanged += (_, _) =>
        {
            if (!IsVisible)
                Clear();   // closed, whichever way: the chat is gone
        };
    }

    // The box is open: what's said joins the chat instead of replacing it, and nothing times out.
    public bool IsChatOpen => IsVisible && InputRow.Visibility == Visibility.Visible;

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
            return;   // stays until you click elsewhere
        }
        Clear();
        Add(text);
        ReplyScroll.ScrollToHome();
        InputRow.Visibility = Visibility.Collapsed;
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

    // One message per line, no gap: yours after the prompt sign, dim; the pet's in plain text.
    private void Add(string text, bool mine = false)
    {
        if (Reply.Inlines.Count > 0)
            Reply.Inlines.Add(new LineBreak());
        if (mine)
            Reply.Inlines.Add(new Run("❯ ") { Foreground = Theme.Accent });
        Reply.Inlines.Add(new Run(text) { Foreground = mine ? Theme.Dim : Theme.Text });
    }

    private void SetStatus(string text)
    {
        StatusLine.Text = text;
        StatusLine.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Clear()
    {
        Reply.Inlines.Clear();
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
        if (e.Key == Key.Escape)
        {
            Hide();
            Dismissed?.Invoke();
        }
        else if (e.Key == Key.Enter && (Input.Text.Trim().Length > 0 || _skippable))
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

    // The pet keeps this one bubble for life: Alt+F4 (or any WM_CLOSE) hides it instead, since a closed
    // window can never Show() again and every right-click/hotkey after would fail. App shutdown ignores Cancel.
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        e.Cancel = true;
        Hide();
        Dismissed?.Invoke();
    }

    private void OnDeactivated(object? sender, EventArgs e)
    {
        if (InputRow.Visibility == Visibility.Visible)
        {
            Hide();   // clicked elsewhere: drop the question
            Dismissed?.Invoke();
        }
    }
}
