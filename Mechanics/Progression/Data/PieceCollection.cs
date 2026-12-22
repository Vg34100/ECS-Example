namespace ECS_Base.Mechanics.Progression.Data
{
    /// <summary>"Collect N pieces for one container" (heart pieces and the like). Pure rules over two counters.</summary>
    public static class PieceCollection
    {
        /// <summary>Adds one piece. Returns true when it completed a set: <paramref name="pieces"/> drops back to 0 and
        /// <paramref name="containers"/> goes up by one.</summary>
        public static bool AddPiece(ref int pieces, ref int containers, int piecesPerContainer)
        {
            if (piecesPerContainer <= 0) return false;
            pieces++;
            if (pieces < piecesPerContainer) return false;
            pieces -= piecesPerContainer;
            containers++;
            return true;
        }
    }
}
