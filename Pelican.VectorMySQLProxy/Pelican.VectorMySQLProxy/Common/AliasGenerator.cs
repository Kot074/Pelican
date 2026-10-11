namespace Pelican.VectorMySQLProxy.Common;

/// <summary>
/// Генератор алиасов в формате <Current_date>_<Id>
/// </summary>
public static class AliasGenerator
{
    /// <summary>
    /// Генерирует алиас в формате yyyy-MM-dd_<Id>
    /// </summary>
    /// <param name="id">ID записи</param>
    /// <returns>Алиас в формате yyyy-MM-dd_<Id></returns>
    public static string Generate(int id)
    {
        var datePart = DateTime.Now.ToString("yyyy-MM-dd");
        return $"{datePart}_{id}";
    }
}
