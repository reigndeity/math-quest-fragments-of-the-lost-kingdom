using System.Collections.Generic;
using UnityEngine;

namespace MathQuest.Data
{
    /// <summary>A bag of questions a level draws from.</summary>
    public abstract class QuestionPoolResource : ScriptableObject
    {
        /// <summary>Appends this pool's picks, in the order they will be asked.</summary>
        public abstract void Pick(List<QuestionResource> into, int countOverride = -1, ICollection<string> avoid = null);

        /// <summary>How many questions a pick gives when the level does not override the count.</summary>
        public abstract int DefaultCount { get; }

        /// <summary>Appends every question this pool can ever give (not a pick), for example to find similar ones.</summary>
        public abstract void CollectAll(List<QuestionResource> into);
    }
}
