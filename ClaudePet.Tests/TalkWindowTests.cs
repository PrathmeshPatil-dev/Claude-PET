using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Controls;
using ClaudePet;

namespace ClaudePet.Tests;

public class TalkWindowTests
{
    [Theory]
    [InlineData(2, 5)]        // short: at least 5 s
    [InlineData(280, 20)]     // ~14 characters a second
    [InlineData(4000, 60)]    // long: at most a minute (hovering keeps it open longer)
    public void Bubble_stays_long_enough_to_read(int length, double seconds) =>
        Assert.Equal(seconds, TalkWindow.ReadingTime(new string('a', length)));

    [Fact]
    public void Open_bubble_keeps_the_chat_until_it_closes() => OnSta(() =>
    {
        var pet = new Window { Left = 200, Top = 400, Width = 100, Height = 100, WindowStyle = WindowStyle.None, ShowInTaskbar = false, ShowActivated = false };
        pet.Show();
        var talk = new TalkWindow();
        try
        {
            talk.Ask(pet);
            talk.Say(pet, "first reply");
            talk.Status(pet, "Fucking around…", 10);
            Assert.Equal(Visibility.Visible, talk.StatusLine.Visibility);
            talk.Say(pet, "second reply");
            talk.Ask(pet);   // right-clicked again while chatting

            Assert.True(talk.IsChatOpen);   // replies don't close the chat
            Assert.Equal(["what next?", "first reply", "second reply"], Lines(talk));   // no second greeting
            Assert.Equal(Visibility.Collapsed, talk.StatusLine.Visibility);   // the answer replaced "working…"
            Assert.All(Messages(talk), m => Assert.True(m.IsReadOnly));   // selectable text, so it can be copied

            talk.Hide();   // stepped aside for a screenshot
            talk.Say(pet, "Saved shot.png");
            Assert.True(talk.IsVisible);
            Assert.Equal(["what next?", "first reply", "second reply", "Saved shot.png"], Lines(talk));   // back, whole

            talk.CloseChat();   // × or Esc
            Assert.False(talk.IsVisible);
            talk.Say(pet, "Ouch!");
            Assert.False(talk.IsChatOpen);
            Assert.Equal(["Ouch!"], Lines(talk));   // a fresh bubble: the old chat is gone
            talk.Say(pet, "Phew!");
            Assert.Equal(["Phew!"], Lines(talk));   // outside a chat a line still replaces the last
        }
        finally
        {
            talk.Hide();
            pet.Close();
        }
    });

    // Each message is a text box; yours sits in a row after the prompt sign.
    private static TextBox[] Messages(TalkWindow talk) =>
        talk.Messages.Children.Cast<UIElement>().Select(m => m as TextBox ?? ((Panel)m).Children.OfType<TextBox>().Single()).ToArray();

    private static string[] Lines(TalkWindow talk) => Messages(talk).Select(m => m.Text).ToArray();

    // WPF windows need an STA thread; xUnit's aren't.
    private static void OnSta(Action test)
    {
        Exception? failed = null;
        var thread = new Thread(() =>
        {
            try
            {
                test();
            }
            catch (Exception ex)
            {
                failed = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failed != null)
            ExceptionDispatchInfo.Capture(failed).Throw();
    }
}
