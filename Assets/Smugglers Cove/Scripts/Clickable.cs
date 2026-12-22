using UnityEngine;

namespace SmugglersCove
{
    /// Anything in the cove that does something when clicked.
    public abstract class Clickable : MonoBehaviour
    {
        /// Shown next to the pointer, such as "Fire the cannon".
        public abstract string Hint { get; }

        public abstract void Click();
    }
}
