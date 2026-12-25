using System.Globalization;

namespace TrackTycoon.Core.Session
{
    /// <summary>The address of a room as people tell it to each other: four numbers, and a port when it is not the usual one.</summary>
    public static class RoomAddress
    {
        public static bool TryParse(string text, ushort usualPort, out string address, out ushort port)
        {
            address = null;
            port = usualPort;
            string[] parts = (text ?? string.Empty).Trim().Split(':');
            string[] numbers = parts[0].Split('.');
            if (parts.Length > 2 || numbers.Length != 4 || (parts.Length == 2 && !TryNumber(parts[1], out port)) || port == 0)
            {
                return false;
            }

            var clean = new string[4];
            for (int i = 0; i < 4; i++)
            {
                if (!TryNumber(numbers[i], out ushort number) || number > 255)
                {
                    return false;
                }

                // Without the leading zeros that some would read as another kind of number.
                clean[i] = number.ToString(CultureInfo.InvariantCulture);
            }

            address = string.Join(".", clean);
            return true;
        }

        static bool TryNumber(string text, out ushort number) => ushort.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out number);
    }
}
