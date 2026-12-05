namespace Ixen.Core
{
    internal interface INetworkWatch
    {
        bool IsOnline();

        void Watch(Connectivity connectivity);
    }
}
