using System.Reflection;

namespace Responde.Tests.TestHelpers;

// Calls a private static helper, so app code doesn't have to be made public just for tests.
public static class PrivateMethod
{
    public static T Invoke<T>(Type type, string name, params object?[] args)
    {
        var method = type.GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new MissingMethodException(type.Name, name);
        return (T)method.Invoke(null, args)!;
    }
}