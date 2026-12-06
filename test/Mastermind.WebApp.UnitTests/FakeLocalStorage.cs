using System.Collections.Generic;
using System.Threading.Tasks;
using Bunit;

namespace Mastermind.WebApp.UnitTests;

// A localStorage for page tests that hands back what the page wrote, as a browser does. The
// page reads storage again before each move, so a canned answer would undo its own saves.
// Writing to it directly stands in for another tab.
internal sealed class FakeLocalStorage
{
    private readonly Dictionary<string, string> _items = [];

    public string? this[string key]
    {
        get => _items.GetValueOrDefault(key);
        set
        {
            if (value is null)
            {
                _items.Remove(key);
            }
            else
            {
                _items[key] = value;
            }
        }
    }

    public void AttachTo(BunitJSInterop jsInterop)
    {
        jsInterop.AddInvocationHandler(new GetItemHandler(this));

        // The matchers do the writing: bUnit has no other hook for a void call's arguments,
        // and writing the same entry again when bUnit asks twice changes nothing.
        jsInterop.SetupVoid("localStorage.setItem", invocation =>
        {
            if (invocation.Arguments is [string key, string value]) this[key] = value;
            return true;
        }).SetVoidResult();

        jsInterop.SetupVoid("localStorage.removeItem", invocation =>
        {
            if (invocation.Arguments is [string key]) this[key] = null;
            return true;
        }).SetVoidResult();

        jsInterop.SetupVoid("mastermindStorage.setItems", invocation =>
        {
            if (invocation.Arguments is [string[][] entries])
            {
                foreach (var entry in entries)
                {
                    if (entry is [var key, var value]) this[key] = value;
                }
            }

            return true;
        }).SetVoidResult();
    }

    private sealed class GetItemHandler(FakeLocalStorage storage)
        : JSRuntimeInvocationHandlerBase<string?>(invocation => invocation.Identifier == "localStorage.getItem", isCatchAllHandler: false)
    {
        protected override Task<string?> HandleAsync(JSRuntimeInvocation invocation)
        {
            SetResultBase(invocation.Arguments is [string key] ? storage[key] : null);
            return base.HandleAsync(invocation);
        }
    }
}
