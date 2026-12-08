using ClaudePet;

namespace ClaudePet.Tests;

public class PetWindowTests
{
    // Physical-pixel clamp that keeps the pet off a neighbouring (different-DPI) monitor while still
    // letting it slide off an outer edge. All coords are physical px; width is the window's.
    [Theory]
    // Laptop (0..1920) primary, external monitor to the RIGHT (1920..3840). width 160.
    [InlineData(1800, 160, 0, 1920, 0, 3840, 1760)]   // near the seam -> clamped fully left of 1920
    [InlineData(500, 160, 0, 1920, 0, 3840, 500)]     // middle -> untouched
    [InlineData(-50, 160, 0, 1920, 0, 3840, -50)]     // off the outer LEFT edge -> allowed (hide trick)
    // External monitor to the LEFT (home 1920..3840, virtual starts at 0).
    [InlineData(1900, 160, 1920, 3840, 0, 3840, 1920)] // can't cross left into the neighbour
    [InlineData(3800, 160, 1920, 3840, 0, 3840, 3800)] // off the outer RIGHT edge -> allowed
    // Single monitor: no neighbours, nothing is clamped (old behaviour unchanged).
    [InlineData(5000, 160, 0, 1920, 0, 1920, 5000)]
    [InlineData(-200, 160, 0, 1920, 0, 1920, -200)]
    public void ClampToHome_keeps_the_pet_off_a_neighbouring_monitor(
        int left, int width, int homeL, int homeR, int allL, int allR, int expected) =>
        Assert.Equal(expected, PetWindow.ClampToHome(left, width, (homeL, homeR), (allL, allR)));
}
