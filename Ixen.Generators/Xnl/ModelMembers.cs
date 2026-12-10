using System.Collections.Generic;

namespace Ixen.Generators.Xnl
{
    internal sealed class ModelMembers : HashSet<string>
    {
        private readonly HashSet<string> _instance = new HashSet<string>();

        public ModelMembers(string typeName)
        {
            TypeName = typeName;
        }

        public string TypeName { get; }

        public void Add(string name, bool isStatic)
        {
            Add(name);

            if (!isStatic)
            {
                _instance.Add(name);
            }
        }

        public bool IsStatic(string name) => Contains(name) && !_instance.Contains(name);
    }
}
