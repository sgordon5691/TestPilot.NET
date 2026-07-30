using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace SampleApp.BUnit.Tests;

/// <summary>A minimal Blazor component, written directly in C# (no .razor file) to keep this
/// demo to a single project - just enough for bUnit to render and assert against.</summary>
public sealed class Greeting : ComponentBase
{
    [Parameter]
    public string Name { get; set; } = "";

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "p");
        builder.AddContent(1, $"Hello, {Name}!");
        builder.CloseElement();
    }
}
