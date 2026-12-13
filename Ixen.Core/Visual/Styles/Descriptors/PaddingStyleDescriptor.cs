namespace Ixen.Core.Visual.Styles.Descriptors
{
    public class PaddingStyleDescriptor : MarginStyleDescriptor
    {
        internal override string Identifier => StyleIdentifier.PADDING;


        internal override bool CanGenerateSource => true;
        internal override string ToSource()
            => $"new {nameof(PaddingStyleDescriptor)} " + SidesSource();
    }
}
