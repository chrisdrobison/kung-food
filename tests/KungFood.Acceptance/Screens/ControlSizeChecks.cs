using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class ControlSizeChecks(Device device)
{
    private static readonly AriaRole[] ControlRoles =
    [
        AriaRole.Button,
        AriaRole.Link,
        AriaRole.Textbox,
        AriaRole.Searchbox,
        AriaRole.Combobox,
        AriaRole.Checkbox,
    ];

    // A tap at the middle of each edge of the area, 1 px inside it, must land on the control or its label.
    // Gives back nothing when it does, else a name for the control.
    private const string TapAreaCheck = """
        (control, size) => {
          if (control.getBoundingClientRect().width <= 1) return null;
          control.scrollIntoView({ block: 'center', inline: 'center' });
          let box = control.getBoundingClientRect();
          for (const label of control.labels ?? []) {
            const l = label.getBoundingClientRect();
            box = new DOMRect(Math.min(box.left, l.left), Math.min(box.top, l.top),
              Math.max(box.right, l.right) - Math.min(box.left, l.left),
              Math.max(box.bottom, l.bottom) - Math.min(box.top, l.top));
          }
          const cx = box.left + box.width / 2;
          const cy = box.top + box.height / 2;
          const dx = size.width / 2 - 1;
          const dy = size.height / 2 - 1;
          for (const [x, y] of [[cx - dx, cy], [cx + dx, cy], [cx, cy - dy], [cx, cy + dy]]) {
            const hit = document.elementFromPoint(x, y);
            const onLabel = [...(control.labels ?? [])].some((label) => hit && label.contains(hit));
            if (!hit || !(control.contains(hit) || onLabel)) {
              return control.getAttribute('aria-label') || control.innerText || control.tagName;
            }
          }
          return null;
        }
        """;

    private ILocator Main => device.Page.GetByRole(AriaRole.Main);

    public async Task ShouldHaveButtonHeightAsync(string name, int height)
    {
        var control = Main.GetByRole(AriaRole.Button, new() { Name = name })
            .Or(Main.GetByRole(AriaRole.Link, new() { Name = name }));
        await Expect(control).ToBeVisibleAsync();
        await ShouldBeHighAsync(control, height);
    }

    public async Task ShouldHaveFieldHeightAsync(string label, int height)
    {
        var field = Main.GetByLabel(label);
        await Expect(field).ToBeVisibleAsync();
        await ShouldBeHighAsync(field, height);
    }

    public async Task EveryControlShouldHaveATapAreaAsync(int width, int height)
    {
        await Expect(Main.GetByRole(AriaRole.Heading).First).ToBeVisibleAsync();
        var missed = new List<string>();
        foreach (var role in ControlRoles)
        {
            foreach (var control in await device.Page.GetByRole(role).AllAsync())
            {
                if (!await control.IsVisibleAsync())
                    continue;
                var missing = await control.EvaluateAsync<string?>(
                    TapAreaCheck,
                    new { width, height }
                );
                if (missing is not null)
                    missed.Add($"{role} \"{missing}\"");
            }
        }
        if (missed.Count > 0)
            throw new Exception(
                $"No {width} by {height} tap area for: {string.Join(", ", missed)}"
            );
    }

    private static async Task ShouldBeHighAsync(ILocator control, int height)
    {
        var box = await control.BoundingBoxAsync();
        if (box is null || Math.Abs(box.Height - height) > 0.5)
            throw new Exception($"Expected a height of {height} px but it is {box?.Height} px");
    }
}
