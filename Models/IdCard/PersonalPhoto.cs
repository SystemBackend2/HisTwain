namespace TwainScanner.Models
{
    public class PersonalPhoto : Personal
    {
        public string? Photo { get; set; }

        public PersonalPhoto(Personal personal)
        {
            Citizenid = personal.Citizenid;
            ThPrefix = personal.ThPrefix;
            ThFirstname = personal.ThFirstname;
            ThMiddlename = personal.ThMiddlename;
            ThLastname = personal.ThLastname;
            EnPrefix = personal.EnPrefix;
            EnFirstname = personal.EnFirstname;
            EnMiddlename = personal.EnMiddlename;
            EnLastname = personal.EnLastname;
            Birthday = personal.Birthday;
            Sex = personal.Sex;
            AddrHouseNo = personal.AddrHouseNo;
            AddrTambol = personal.AddrTambol;
            AddrAmphur = personal.AddrAmphur;
            AddrProvince = personal.AddrProvince;
            Issue = personal.Issue;
            Expire = personal.Expire;
            Issuer = personal.Issuer;
        }
    }
}
