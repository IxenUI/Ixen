using Ixen.Core;

namespace Ixen.Platform.Browser
{
    internal sealed class BrowserClipboard : IClipboard
    {
        private string _text = string.Empty;

        public string GetText() => _text;

        public void SetText(string text)
        {
            _text = text ?? string.Empty;
            BrowserInterop.WriteClipboard(_text);
        }

        internal void Pasted(string text) => _text = text ?? string.Empty;
    }
}
