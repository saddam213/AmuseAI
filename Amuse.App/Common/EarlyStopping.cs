namespace Amuse.App.Common
{
    /// <summary>
    /// When beam search stops and returns the completed beams.
    /// </summary>
    public enum EarlyStopping
    {
        /// <summary>
        /// Return all completed beams
        /// </summary>
        None = 0,

        /// <summary>
        /// Stop processing and return all completed beams when a best beam has been found.
        /// </summary>
        BestBeam = 1,

        /// <summary>
        /// Stop processing and return all completed beams when {n} beams are completed.
        /// </summary>
        BeamCount = 2
    }
}
