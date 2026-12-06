namespace Mastermind.WebApp.Services;

// The theme on the page, as the theme menu last read or set it, for components that word
// things by theme. Null until the menu has read it.
public sealed class CurrentTheme
{
    public string? Id { get; private set; }

    // Raised outside any event handler of the component listening, so it must re-render
    // through InvokeAsync.
    public event Action? Changed;

    // Electronic draws its black key pegs as red lights, so the page calls them red there.
    public string BlackKeyPegWord => Id == "electronic" ? "red" : "black";

    public void Set(string id)
    {
        if (id == Id) return;

        Id = id;
        Changed?.Invoke();
    }
}
