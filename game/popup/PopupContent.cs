using System.Collections.Generic;

namespace ScopeCreep.Game.popup;



/**
 *  What a popup says: a bold title, then one short line per fact. Every popup in the game uses this.
 *  Deliberately simple; meant to be replaced by a styled card once the art lands.
 */
public record PopupContent(string title, IReadOnlyList<string> lines);
