using PCSC;
using PCSC.Exceptions;
using PCSC.Iso7816;
using PCSC.Utils;
using System.Text;
using TwainScanner.Models;

namespace TwainScanner.Components
{
    public class IdCardReaderService
    {
        private readonly ISCardContext _context;
        private readonly ISCardReader _reader;

        private SCardError _error;
        private IntPtr _intPtr;
        private IIdCardApduCommand _apdu;

        public IdCardReaderService()
        {
            _context = ContextFactory.Instance.Establish(SCardScope.System);
            _reader = new SCardReader(_context);
            _apdu = new IdCardApduCommandType02();
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        }

        public static List<string> GetAllReaders()
        {
            using var ctx = ContextFactory.Instance.Establish(SCardScope.System);
            return ctx.GetReaders().ToList();
        }

        public PersonalPhoto? ReadCard(string? readerName = null)
        {
            try
            {
                Open(readerName);
                Personal personal = GetPersonalInfo();
                return GetPersonalPhoto(personal);
            }
            finally
            {
                try { _reader.Disconnect(SCardReaderDisposition.Leave); } catch { }
                try { _context.Release(); } catch { }
            }
        }

        private PersonalPhoto GetPersonalPhoto(Personal personal)
        {
            var stream = new MemoryStream();
            try
            {
                var photo = new PersonalPhoto(personal);
                foreach (var cmd in _apdu.PhotoCommand)
                {
                    byte[] buf = SendCommand(cmd);
                    stream.Write(buf, 0, buf.Length);
                }
                stream.Seek(0, SeekOrigin.Begin);
                photo.Photo = $"data:image/jpeg;base64,{Convert.ToBase64String(stream.ToArray())}";
                return photo;
            }
            finally { stream.Dispose(); }
        }

        private Personal GetPersonalInfo()
        {
            var personal = new Personal();

            personal.Citizenid = Decode(SendCommand(_apdu.CitizenIDCommand));

            string info = Decode(SendCommand(_apdu.PersonalInfoCommand));
            var th = new PersonalInfo(info.Substring(0, 100));
            var en = new PersonalInfo(info.Substring(100, 100));

            personal.ThPrefix = th.Prefix;
            personal.ThFirstname = th.FirstName;
            personal.ThMiddlename = th.MiddleName;
            personal.ThLastname = th.LastName;
            personal.EnPrefix = en.Prefix;
            personal.EnFirstname = en.FirstName;
            personal.EnMiddlename = en.MiddleName;
            personal.EnLastname = en.LastName;

            string dob = info.Substring(200, 8);
            personal.Birthday = new DateTime(int.Parse(dob[..4]) - 543, int.Parse(dob.Substring(4, 2)), int.Parse(dob.Substring(6, 2)), 0, 0, 0, DateTimeKind.Local);
            personal.Sex = info.Substring(208, 1);

            var addr = new AddressInfo(Decode(SendCommand(_apdu.AddressInfoCommand)));
            personal.AddrHouseNo = addr.HouseNo;
            personal.AddrTambol = addr.SubDistrict;
            personal.AddrAmphur = addr.District;
            personal.AddrProvince = addr.Province;

            string issueExpire = Decode(SendCommand(_apdu.CardIssueExpireCommand));
            personal.Issue = new DateTime(int.Parse(issueExpire[..4]) - 543, int.Parse(issueExpire.Substring(4, 2)), int.Parse(issueExpire.Substring(6, 2)), 0, 0, 0, DateTimeKind.Local);
            personal.Expire = new DateTime(int.Parse(issueExpire.Substring(8, 4)) - 543, int.Parse(issueExpire.Substring(12, 2)), int.Parse(issueExpire.Substring(14, 2)), 0, 0, 0, DateTimeKind.Local);
            personal.Issuer = Decode(SendCommand(_apdu.CardIssuerCommand));

            return personal;
        }

        private void Open(string? readerName)
        {
            Thread.Sleep(500);

            string[] readers = _context.GetReaders();
            if (readers.Length == 0)
                throw new PCSCException(SCardError.NoReadersAvailable, "No smart card reader found.");

            string name = string.IsNullOrWhiteSpace(readerName) ? readers[0] : readerName;

            _error = _reader.Connect(name, SCardShareMode.Shared, SCardProtocol.T0 | SCardProtocol.T1);

            _intPtr = _reader.ActiveProtocol switch
            {
                SCardProtocol.T0 => SCardPCI.T0,
                SCardProtocol.T1 => SCardPCI.T1,
                _ => SCardPCI.Raw
            };

            _error = _reader.Status(out _, out _, out _, out byte[] atrs);

            if (atrs == null || atrs.Length < 2)
                throw new PCSCException(SCardError.InvalidAtr);

            if (atrs[0] == 0x3B && atrs[1] == 0x67)
                _apdu = new IdCardApduCommandType01();

            if (!SelectApplet())
                throw new Exception("SmartCard not supported (Cannot select Ministry of Interior Applet).");
        }

        private bool SelectApplet()
        {
            byte[] cmd = _apdu.Select(_apdu.MinistryOfInteriorAppletCommand);
            byte[] buf = new byte[256];
            _error = _reader.Transmit(_intPtr, cmd, ref buf);
            HandleError();
            var resp = new ResponseApdu(buf, IsoCase.Case2Short, _reader.ActiveProtocol);
            return resp.SW1.Equals((byte)SW1Code.NormalDataResponse) || resp.SW1.Equals((byte)SW1Code.Normal);
        }

        private byte[] SendCommand(byte[] command)
        {
            byte[] buf = new byte[256];
            _error = _reader.Transmit(_intPtr, command, ref buf);
            HandleError();

            var resp = new ResponseApdu(buf, IsoCase.Case2Short, _reader.ActiveProtocol);
            if (resp.SW1.Equals((byte)SW1Code.NormalDataResponse))
            {
                command = _apdu.GetResponse().Concat(new byte[] { resp.SW2 }).ToArray();
                buf = new byte[258];
                _error = _reader.Transmit(_intPtr, command, ref buf);
                HandleError();
                if (buf.Length - resp.SW2 == 2)
                    return buf.Take(buf.Length - 2).ToArray();
            }
            return buf;
        }

        private void HandleError()
        {
            if (_error != SCardError.Success)
                throw new PCSCException(_error, SCardHelper.StringifyError(_error));
        }

        private static string Decode(byte[] bytes)
        {
            byte[] utf8 = Encoding.Convert(Encoding.GetEncoding("TIS-620"), Encoding.UTF8, bytes);
            return Encoding.UTF8.GetString(utf8);
        }
    }

    public interface IIdCardApduCommand
    {
        byte[] GetResponse();
        byte[] Select(byte[] command);
        byte[] MinistryOfInteriorAppletCommand { get; }
        byte[] CitizenIDCommand { get; }
        byte[] PersonalInfoCommand { get; }
        byte[] AddressInfoCommand { get; }
        byte[] CardIssueExpireCommand { get; }
        byte[] CardIssuerCommand { get; }
        byte[][] PhotoCommand { get; }
    }

    public abstract class IdCardApduCommand : IIdCardApduCommand
    {
        public byte[] MinistryOfInteriorAppletCommand => new byte[] { 0xA0, 0x00, 0x00, 0x00, 0x54, 0x48, 0x00, 0x01 };
        public byte[] CitizenIDCommand => new byte[] { 0x80, 0xb0, 0x00, 0x04, 0x02, 0x00, 0x0d };
        public byte[] PersonalInfoCommand => new byte[] { 0x80, 0xb0, 0x00, 0x11, 0x02, 0x00, 0xd1 };
        public byte[] AddressInfoCommand => new byte[] { 0x80, 0xb0, 0x15, 0x79, 0x02, 0x00, 0x64 };
        public byte[] CardIssueExpireCommand => new byte[] { 0x80, 0xb0, 0x01, 0x67, 0x02, 0x00, 0x12 };
        public byte[] CardIssuerCommand => new byte[] { 0x80, 0xb0, 0x00, 0xf6, 0x02, 0x00, 0x64 };
        public byte[][] PhotoCommand => new byte[][]
        {
            new byte[]{ 0x80, 0xB0, 0x01, 0x7B, 0x02, 0x00, 0xFF },
            new byte[]{ 0x80, 0xB0, 0x02, 0x7A, 0x02, 0x00, 0xFF },
            new byte[]{ 0x80, 0xB0, 0x03, 0x79, 0x02, 0x00, 0xFF },
            new byte[]{ 0x80, 0xB0, 0x04, 0x78, 0x02, 0x00, 0xFF },
            new byte[]{ 0x80, 0xB0, 0x05, 0x77, 0x02, 0x00, 0xFF },
            new byte[]{ 0x80, 0xB0, 0x06, 0x76, 0x02, 0x00, 0xFF },
            new byte[]{ 0x80, 0xB0, 0x07, 0x75, 0x02, 0x00, 0xFF },
            new byte[]{ 0x80, 0xB0, 0x08, 0x74, 0x02, 0x00, 0xFF },
            new byte[]{ 0x80, 0xB0, 0x09, 0x73, 0x02, 0x00, 0xFF },
            new byte[]{ 0x80, 0xB0, 0x0A, 0x72, 0x02, 0x00, 0xFF },
            new byte[]{ 0x80, 0xB0, 0x0B, 0x71, 0x02, 0x00, 0xFF },
            new byte[]{ 0x80, 0xB0, 0x0C, 0x70, 0x02, 0x00, 0xFF },
            new byte[]{ 0x80, 0xB0, 0x0D, 0x6F, 0x02, 0x00, 0xFF },
            new byte[]{ 0x80, 0xB0, 0x0E, 0x6E, 0x02, 0x00, 0xFF },
            new byte[]{ 0x80, 0xB0, 0x0F, 0x6D, 0x02, 0x00, 0xFF },
            new byte[]{ 0x80, 0xB0, 0x10, 0x6C, 0x02, 0x00, 0xFF },
            new byte[]{ 0x80, 0xB0, 0x11, 0x6B, 0x02, 0x00, 0xFF },
            new byte[]{ 0x80, 0xB0, 0x12, 0x6A, 0x02, 0x00, 0xFF },
            new byte[]{ 0x80, 0xB0, 0x13, 0x69, 0x02, 0x00, 0xFF },
            new byte[]{ 0x80, 0xB0, 0x14, 0x68, 0x02, 0x00, 0xFF },
        };
        public abstract byte[] GetResponse();
        public byte[] Select(byte[] command)
        {
            byte[] sel = new byte[] { 0x00, 0xA4, 0x04, 0x00, (byte)command.Length };
            return sel.Concat(command).ToArray();
        }
    }

    public class IdCardApduCommandType01 : IdCardApduCommand
    {
        public override byte[] GetResponse() => new byte[] { 0x00, 0xc0, 0x00, 0x01 };
    }

    public class IdCardApduCommandType02 : IdCardApduCommand
    {
        public override byte[] GetResponse() => new byte[] { 0x00, 0xc0, 0x00, 0x00 };
    }
}
