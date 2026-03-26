using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using TwainScanner.Components;
using TwainScanner.Models;

namespace TwainScanner.WebSocket
{
    public class WebSocketHandler
    {
        private readonly TcpListener _server;

        public WebSocketHandler(string ip, int port)
        {
            _server = new TcpListener(IPAddress.Parse(ip), port);
        }

        public void Run()
        {
            _server.Start();
            Program.Log("[WebSocket] Listening on port 8100");

            while (true)
            {
                try
                {
                    Program.Log("[WebSocket] Waiting for client...");
                    var client = _server.AcceptTcpClient();
                    Program.Log("[WebSocket] Client connected");

                    var clientThread = new Thread(() => HandleClient(client));
                    clientThread.IsBackground = true;
                    clientThread.Start();
                }
                catch (Exception ex)
                {
                    Program.Log($"[WebSocket] Accept error: {ex.Message}");
                }
            }
        }

        private void HandleClient(TcpClient client)
        {
            var stream = client.GetStream();

            while (client.Connected)
            {
                try
                {
                    while (client.Available < 3)
                    {
                        if (!client.Connected) return;
                        Thread.Sleep(10);
                    }

                    string message = Receive(client, stream);
                    Program.Log($"[WebSocket] Received: {message}");

                    if (string.IsNullOrEmpty(message))
                        continue;

                    ScanRequest? request = null;
                    try { request = JsonConvert.DeserializeObject<ScanRequest>(message); }
                    catch (Exception ex) { Program.Log($"[WebSocket] Deserialize error: {ex.Message}"); }

                    if (request?.Type == "IE" && !string.IsNullOrWhiteSpace(request.Url))
                    {
                        Program.Log($"[WebSocket] OpenIE: {request.Url}");
                        try
                        {
                            System.Diagnostics.Process.Start(
                                @"c:\program files\internet explorer\iexplore.exe", request.Url);
                        }
                        catch (Exception ex) { Program.Log($"[WebSocket] OpenIE error: {ex.Message}"); }
                    }
                    else if (request?.Type == "ScanImage" && request.Param != null)
                    {
                        Program.Log($"[WebSocket] ScanImage: scannerID={request.Param.scannerID} dpi={request.Param.dpi} color={request.Param.color} duplex={request.Param.duplex}");
                        Exception? scanError = null;
                        int pageCount = 0;
                        var results = new List<ResponseScanner>();

                        var staThread = new Thread(() =>
                        {
                            try
                            {
                                TwainScannerService.ScanStreaming(request.Param, page =>
                                {
                                    pageCount++;
                                    Program.Log($"[WebSocket] Collected page {pageCount}");
                                    results.Add(page);
                                });
                            }
                            catch (Exception ex)
                            {
                                scanError = ex;
                                Program.Log("[WebSocket][ERROR] " + ex);
                            }
                        });
                        staThread.SetApartmentState(ApartmentState.STA);
                        staThread.Start();
                        staThread.Join(TimeSpan.FromSeconds(300));

                        if (scanError != null)
                            Send(stream, JsonConvert.SerializeObject(new { error = scanError.Message }));
                        else if (pageCount == 0)
                        {
                            Program.Log("[WebSocket] No pages scanned - sending empty result");
                            Send(stream, JsonConvert.SerializeObject(new { 
                                error = "No pages scanned - scanner may be out of paper or cancelled",
                                pages = 0 
                            }));
                        }
                        else
                        {
                            Program.Log($"[WebSocket] Sending all {pageCount} page(s)");
                            Send(stream, JsonConvert.SerializeObject(results));
                        }
                    }
                }
                catch (Exception ex)
                {
                    Program.Log($"[WebSocket] HandleClient error: {ex.Message}");
                    break;
                }
            }
            Program.Log("[WebSocket] Client disconnected");
            client.Close();
        }

        private string Receive(TcpClient client, NetworkStream stream)
        {
            byte[] bytes = new byte[client.Available];
            stream.Read(bytes, 0, bytes.Length);
            string s = Encoding.UTF8.GetString(bytes);

            if (Regex.IsMatch(s, "^GET", RegexOptions.IgnoreCase))
            {
                string swk = Regex.Match(s, "Sec-WebSocket-Key: (.*)").Groups[1].Value.Trim();
                string swka = swk + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11";
                byte[] swkaSha1 = SHA1.Create().ComputeHash(Encoding.UTF8.GetBytes(swka));
                string swkaSha1Base64 = Convert.ToBase64String(swkaSha1);

                byte[] response = Encoding.UTF8.GetBytes(
                    "HTTP/1.1 101 Switching Protocols\r\n" +
                    "Connection: Upgrade\r\n" +
                    "Upgrade: websocket\r\n" +
                    "Sec-WebSocket-Accept: " + swkaSha1Base64 + "\r\n\r\n");

                stream.Write(response, 0, response.Length);
                return string.Empty;
            }

            bool fin = (bytes[0] & 0b10000000) != 0;
            int opcode = bytes[0] & 0b00001111;
            bool masked = (bytes[1] & 0b10000000) != 0;
            int msgLen = bytes[1] & 0b01111111;
            int offset = 2;

            if (msgLen == 126) { msgLen = BitConverter.ToUInt16(new byte[] { bytes[3], bytes[2] }, 0); offset = 4; }
            else if (msgLen == 127) { offset = 10; }

            byte[] decoded = new byte[msgLen];
            if (masked)
            {
                byte[] masks = new byte[] { bytes[offset], bytes[offset + 1], bytes[offset + 2], bytes[offset + 3] };
                offset += 4;
                for (int i = 0; i < msgLen; i++)
                    decoded[i] = (byte)(bytes[offset + i] ^ masks[i % 4]);
            }
            else
            {
                Array.Copy(bytes, offset, decoded, 0, msgLen);
            }

            return Encoding.UTF8.GetString(decoded);
        }

        private void Send(NetworkStream stream, string text)
        {
            byte[] payload = Encoding.UTF8.GetBytes(text);
            byte[] frame;

            if (payload.Length <= 125)
            {
                frame = new byte[2 + payload.Length];
                frame[0] = 0x81;
                frame[1] = (byte)payload.Length;
                Array.Copy(payload, 0, frame, 2, payload.Length);
            }
            else if (payload.Length <= 65535)
            {
                frame = new byte[4 + payload.Length];
                frame[0] = 0x81;
                frame[1] = 126;
                frame[2] = (byte)(payload.Length >> 8);
                frame[3] = (byte)(payload.Length & 0xFF);
                Array.Copy(payload, 0, frame, 4, payload.Length);
            }
            else
            {
                frame = new byte[10 + payload.Length];
                frame[0] = 0x81;
                frame[1] = 127;
                byte[] lenBytes = BitConverter.GetBytes((long)payload.Length);
                for (int i = 0; i < 8; i++) frame[2 + i] = lenBytes[7 - i];
                Array.Copy(payload, 0, frame, 10, payload.Length);
            }

            stream.Write(frame, 0, frame.Length);
        }
    }
}
