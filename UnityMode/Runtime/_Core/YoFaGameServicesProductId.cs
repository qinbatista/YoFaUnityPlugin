namespace YoFaUnityPlugin.YoFaGameServices
{
    /// <summary>Shared canonical product-ID rules used by configuration and optional IAP modules.</summary>
    public static class YoFaGameServicesProductId
    {
        public const string Example = "com.company.appname.coin500";
        public const string EconomyExample = "COM_COMPANY_APPNAME_COIN500";

        public static bool IsCanonical(string productId)
        {
            if (string.IsNullOrWhiteSpace(productId)) return false;
            string[] segments = productId.Split('.');
            if (segments.Length < 3) return false;
            foreach (string segment in segments)
            {
                if (segment.Length == 0 || segment[0] == '-' || segment[segment.Length - 1] == '-') return false;
                foreach (char character in segment)
                {
                    bool isLowercaseLetter = character >= 'a' && character <= 'z';
                    bool isNumber = character >= '0' && character <= '9';
                    if (!isLowercaseLetter && !isNumber && character != '-') return false;
                }
            }

            return true;
        }

        public static string GetValidationMessage(string productId)
        {
            return "Product ID '" + productId + "' must use lowercase reverse-domain format like '" + Example + "'.";
        }

        /// <summary>Derive Unity Economy's uppercase resource ID from the lowercase canonical store SKU.</summary>
        public static string ToEconomyResourceId(string productId)
        {
            return IsCanonical(productId) ? productId.Replace('.', '_').ToUpperInvariant() : string.Empty;
        }

        public static bool IsCanonicalEconomyResourceId(string resourceId)
        {
            if (string.IsNullOrWhiteSpace(resourceId)) return false;
            foreach (char character in resourceId)
            {
                bool isUppercaseLetter = character >= 'A' && character <= 'Z';
                bool isNumber = character >= '0' && character <= '9';
                if (!isUppercaseLetter && !isNumber && character != '_') return false;
            }

            return true;
        }

        public static string GetEconomyValidationMessage(string resourceId)
        {
            return "Unity Economy resource ID '" + resourceId + "' must contain only uppercase letters, numbers, or underscores, like '" + EconomyExample + "'.";
        }
    }
}
