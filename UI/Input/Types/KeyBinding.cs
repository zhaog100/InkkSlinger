using Microsoft.Xna.Framework.Input;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class KeyBinding : InputBinding
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<KeyBinding>();

    public Keys Key { get; set; }

    public ModifierKeys Modifiers { get; set; }

    public KeyGesture Gesture
    {
        get
        {
            Log.Debug("[KeyBinding] Gesture getter accessed, returning Key={Key}, Modifiers={Modifiers}", Key, Modifiers);
            return new KeyGesture(Key, Modifiers);
        }
        set
        {
            Log.Debug("[KeyBinding] Gesture setter called with Key={Key}, Modifiers={Modifiers}", value.Key, value.Modifiers);
            Key = value.Key;
            Modifiers = value.Modifiers;
            Log.Debug("[KeyBinding] Gesture setter completed, Key={Key}, Modifiers={Modifiers}", Key, Modifiers);
        }
    }

    public bool Matches(Keys key, ModifierKeys modifiers)
    {
        Log.Debug("[KeyBinding] Matches called with key={Key}, modifiers={Modifiers}", key, modifiers);
        var keyMatch = Key == key;
        var modifiersMatch = Modifiers == modifiers;
        var result = keyMatch && modifiersMatch;
        Log.Debug("[KeyBinding] Matches comparing this.Key={ThisKey}, this.Modifiers={ThisModifiers} -> keyMatch={KeyMatch}, modifiersMatch={ModifiersMatch}, result={Result}",
            Key, Modifiers, keyMatch, modifiersMatch, result);
        return result;
    }

    public string GetDisplayString()
    {
        Log.Debug("[KeyBinding] GetDisplayString called for Key={Key}, Modifiers={Modifiers}", Key, Modifiers);
        var result = KeyGesture.Format(Key, Modifiers);
        Log.Debug("[KeyBinding] GetDisplayString returning result={Result}", result);
        return result;
    }
}
