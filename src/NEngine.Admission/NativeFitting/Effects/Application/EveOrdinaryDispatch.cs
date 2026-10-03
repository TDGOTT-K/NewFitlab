namespace NEngine.Admission.NativeFitting;

internal static class EveOrdinaryDispatch
{
    internal static bool Marker(int id) => id is 12 or 13 or 11 or 2663 or 16 or 40 or 42;

    internal static bool UnreviewedSpecial(EveFitInstance item, int id)
    {
        // Exact classification predicates from the sealed 447-692 loop and 28 dispatch windows.
        // Their helpers are not admitted here; in particular pre-state validation must never be swallowed.
        if (id is 38 or 8037 or 6995 or 2152 or 3674) return true;
        if (item.CategoryId == 7)
        {
            if (item.GroupId == 53 && id == 10 || item.GroupId == 862 && id == 101
                || item.GroupId == 76 && id == 48) return true;
            if (id is 2670 or 6184 or 6187 or 6197 or 6425 or 6426 or 3380 or 8117 or 8121
                or 39 or 5934 or 6422 or 6423 or 6424 or 6427 or 6470
                or 7166 or 4 or 26 or 27 or 6185 or 6186 or 6188 or 4936 or 5275 or 6651 or 6652)
                return true;
            if (item.GroupId == 1770 && id is 6732 or 6733 or 6734 or 6735 or 6736) return true;
            if (item.GroupId == 4807 && id == 101) return true;
            if (id is 6753 or 4921 or 6208 or 12126 or 6063 or 4928 or 6484 or 12916
                or 8364 or 54 or 55 or 2255 or 6476 or 6477 or 6478 or 6479 or 6481 or 6482 or 6513
                or 67 or 2726 or 1738 or 2757 or 46 or 47 or 6428 or 6714) return true;
        }
        if (item.CategoryId == 8)
        {
            if (item.GroupId is 90 or 863 or 864 && id == 2971) return true;
            if (item.GroupId == 908 && id is 6848 or 6849) return true;
            if (item.TypeId == 32782 && id == 103 || item.GroupId == 4808 && id == 12174) return true;
            if (item.GroupId is 548 or 4088 && id == 127) return true;
        }
        return false;
    }
}
