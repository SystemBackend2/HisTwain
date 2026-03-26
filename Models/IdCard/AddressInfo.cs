namespace TwainScanner.Models
{
    public class AddressInfo
    {
        public string HouseNo { get; set; }
        public string VillageNo { get; set; }
        public string Lane { get; set; }
        public string Road { get; set; }
        public string SubDistrict { get; set; }
        public string District { get; set; }
        public string Province { get; set; }

        public AddressInfo(string addressInfo)
        {
            string[] infos = addressInfo.Split('#');
            HouseNo = infos[0].Trim();
            VillageNo = infos[1].Trim();
            Lane = infos[2].Trim();
            Road = infos[3].Trim();
            SubDistrict = infos[5].Trim();
            District = infos[6].Trim();
            Province = infos[7].Trim();
        }
    }
}
