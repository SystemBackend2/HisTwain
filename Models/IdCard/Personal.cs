using Newtonsoft.Json;

namespace TwainScanner.Models
{
    public class Personal
    {
        public string? Citizenid { get; set; }
        public DateTime Birthday { get; set; }
        public string? Sex { get; set; }
        public string? AddrHouseNo { get; set; }
        public string? AddrTambol { get; set; }
        public string? AddrAmphur { get; set; }
        public string? AddrProvince { get; set; }

        [JsonProperty("Th_Prefix")]
        public string? ThPrefix { get; set; }

        [JsonProperty("Th_Firstname")]
        public string? ThFirstname { get; set; }

        [JsonProperty("Th_Middlename")]
        public string? ThMiddlename { get; set; }

        [JsonProperty("Th_Lastname")]
        public string? ThLastname { get; set; }

        [JsonProperty("En_Prefix")]
        public string? EnPrefix { get; set; }

        [JsonProperty("En_Firstname")]
        public string? EnFirstname { get; set; }

        [JsonProperty("En_Middlename")]
        public string? EnMiddlename { get; set; }

        [JsonProperty("En_Lastname")]
        public string? EnLastname { get; set; }

        public DateTime Issue { get; set; }
        public DateTime Expire { get; set; }
        public string? Issuer { get; set; }
    }
}
