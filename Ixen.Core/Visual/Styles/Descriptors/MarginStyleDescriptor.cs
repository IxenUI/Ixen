namespace Ixen.Core.Visual.Styles.Descriptors
{
    public class MarginStyleDescriptor : SpaceStyleDescriptor
    {
        internal override string Identifier => StyleIdentifier.MARGIN;

        public void Set(SpaceStyleDescriptor spaceDescriptor)
        {
            Top = spaceDescriptor.Top;
            Right = spaceDescriptor.Right;
            Bottom = spaceDescriptor.Bottom;
            Left = spaceDescriptor.Left;
        }


        internal override bool CanGenerateSource => true;
        internal override string ToSource()
            => $"new {nameof(MarginStyleDescriptor)} " + SidesSource();

        internal string SidesSource()
            => "{ " +
                    $"{nameof(Top)} = new {nameof(SizeStyleDescriptor)} " +
                    "{ " + Top.PlainFields() + "}, " +

                    $"{nameof(Right)} = new {nameof(SizeStyleDescriptor)} " +
                    "{ " + Right.PlainFields() + "}, " +

                    $"{nameof(Bottom)} = new {nameof(SizeStyleDescriptor)} " +
                    "{ " + Bottom.PlainFields() + "}, " +

                    $"{nameof(Left)} = new {nameof(SizeStyleDescriptor)} " +
                    "{ " + Left.PlainFields() + "}, " +
                "}";
    }
}
