namespace MercHavoc.Common.Piloting;

/// <summary>
///     Which way a walker turns its body off its opponent, so that the arm with more of its structure left is in front and takes
///     the shots meant for the other one and the hull. It faces its opponent while both arms are about as good, once the arm in
///     front is worn, so that turning never costs one, and with an arm gone.
/// </summary>
public sealed class GoodSide
{
    /// <summary>How far the body turns, in degrees.</summary>
    public const float Angle = 30f;

    // By how much of its structure an arm is better than the other, and the least the one in front has.
    private const double Better = 0.15;
    private const double Least = 0.65;

    private int _turn;

    /// <summary>
    ///     The way to turn with the parts of their structure the <paramref name="left" /> and the <paramref name="right" /> arm have
    ///     left, from 0 to 1: 1 for counter-clockwise, which puts the right arm in front, -1 for clockwise, 0 to face the opponent.
    /// </summary>
    public int Turn(double left, double right)
    {
        if (right - left > Better)
            _turn = 1;
        else if (left - right > Better)
            _turn = -1;
        var (front, back) = _turn > 0 ? (right, left) : (left, right);
        if (front < Least || back <= 0)
            _turn = 0;
        return _turn;
    }
}
