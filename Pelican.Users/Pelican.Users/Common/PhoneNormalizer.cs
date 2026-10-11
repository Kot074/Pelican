namespace Pelican.Users.Common;

public static class PhoneNormalizer
{
    public static string Normalize(string phone)
    {
        var cleaned = new string(phone.Where(char.IsDigit).ToArray());
        
        if (cleaned.Length == 11 && cleaned.StartsWith("8"))
        {
            cleaned = cleaned[1..];
        }
        
        if (cleaned.Length == 11 && cleaned.StartsWith("7"))
        {
            cleaned = cleaned[1..];
        }
        
        if (cleaned.Length != 10)
        {
            throw new ArgumentException($"Invalid phone length: {cleaned.Length}. Expected 10 digits.");
        }
        
        return cleaned;
    }
}
