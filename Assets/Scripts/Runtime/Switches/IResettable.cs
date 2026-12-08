namespace OsrDungeon
{
    /// <summary>A world element that can be put back the way it was when play started (a Gym station reset).</summary>
    public interface IResettable
    {
        void ResetToStart();
    }
}
