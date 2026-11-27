namespace Descent.Core
{
    public enum VerticalStatus { OnSlope, High, Low }
    public enum LateralStatus { Centered, Left, Right }

    public readonly struct ApproachStatus
    {
        public VerticalStatus Vertical { get; }
        public LateralStatus Lateral { get; }
        public bool IsCorrect => Vertical == VerticalStatus.OnSlope && Lateral == LateralStatus.Centered;

        public ApproachStatus(VerticalStatus vertical, LateralStatus lateral)
        {
            Vertical = vertical;
            Lateral = lateral;
        }
    }
}
