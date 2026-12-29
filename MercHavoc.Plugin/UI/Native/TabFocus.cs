using MercHavoc.Common.Requirements;
using UnityEngine;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>
///     Keeps the focus off the tabs and every page in them while the escape menu is open in front, so Submit doesn't press the
///     control clicked last and the stick moves no focus. It is on the object that holds the tabs' toggles and panels.
/// </summary>
[Feature(MenuTabs.FeatureName)]
[RequiresMember(typeof(PanelNavigation), nameof(PanelNavigation._escapeMenuManager))]
internal sealed class TabFocus : MonoBehaviour
{
    private UiEscapeMenuManager? _escapeMenu;

    private void Start() => _escapeMenu = EscapeMenus.Of(this);

    private void Update()
    {
        if (_escapeMenu != null && _escapeMenu.PanelOpen)
            NavigationKeys.Release(transform);
    }
}
