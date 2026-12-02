namespace Core.SystemModules
{
    // Parts are run-local experience; overflow is retained across refits.
    public sealed class RunExperienceState
    {
        public int Level { get; private set; } = 1;
        public long Parts { get; private set; }
        public long RequiredParts => 30L + 15L * (Level - 1);
        public bool CanLevelUp => Parts >= RequiredParts;
        public void Add(int amount) { if (amount > 0) Parts += amount; }
        public bool TryLevelUp()
        {
            if (!CanLevelUp) return false;
            Parts -= RequiredParts;
            Level++;
            return true;
        }
    }
}
