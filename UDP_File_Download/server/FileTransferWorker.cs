using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.IO;

public class FileTransferWorker
{
    const int CHUNK_SIZE = 999;//max data chunk size 
    const int MAX_NUM_OF_TIMEOUTS = 5; //maximum number of tries to send a message before timeout
    const int TIMEOUT_TIME = 1000;
    public class Job
    {
        public string Filename;
        public IPEndPoint ClientEndpoint;
        public UdpClient TransferSocket;

        public Job(string filename, IPEndPoint clientEndpoint, UdpClient transferSocket)
        {
            Filename = filename;
            ClientEndpoint = clientEndpoint;
            TransferSocket = transferSocket;
        }
    }

    // Implement Run — see assignment specification
    // (Job: Filename, ClientEndpoint, TransferSocket).
    //async to allow for awaiting a client message
    public static void Run(object jobObject)
    {
        Job job = (Job)jobObject;
        if (!File.Exists(UdpFileServer.FilePath(job.Filename)))//check requested file exists, adds filepath on from the server
        {
            Console.WriteLine("File Not found");
            string response = $"ERR {job.Filename} NOT_FOUND";
            UdpFileServer.SendControlReply(job.ClientEndpoint, response);//send error back to the client
            job.TransferSocket.Close();
            return;
        }
        IPEndPoint dummyEndpoint = new IPEndPoint(IPAddress.Any, 0);//dummyendpoint when flushing the port after a timeout
        IPEndPoint sender = new IPEndPoint(IPAddress.Any, 0);
        int timeout = TIMEOUT_TIME;
        string message = "";
        bool success = false;//has message been successfuly sent
        FileInfo fileInfo = new FileInfo(UdpFileServer.FilePath(job.Filename));//gets information about the file and the length
        long fileSize = fileInfo.Length;//long in case of large file (several GB)
        string okMessage = $"OK {job.Filename} SIZE {fileSize} PORT {UdpFileServer.PublicPort(job.TransferSocket)}";
        for (int i = 0; i < MAX_NUM_OF_TIMEOUTS; i++)
        {
            job.TransferSocket.Client.ReceiveTimeout = timeout;//sets timeout
            UdpFileServer.SendControlReply(job.ClientEndpoint, okMessage);//send messag via the server to the client
            try
            {
                byte[] data = job.TransferSocket.Receive(ref sender);//gets response and updates the sender
                message = Encoding.ASCII.GetString(data);
                success = true;
                break;
            }
            catch (SocketException)
            {
                job.TransferSocket.Client.ReceiveTimeout = 1;//flush bytes of an
                try { while (true) job.TransferSocket.Receive(ref dummyEndpoint); }
                catch (SocketException) { }
                timeout += TIMEOUT_TIME;//additively increase timeout
            }
        }
        if (!success)//>5 timeouts, abandon file
        {
            Console.WriteLine($"ERROR {job.Filename} timeout - file abandoned");
            job.TransferSocket.Close();
            return;
        }

        //used to only pull the required bytes for that send into the memory so large files don't overflow the memory
        using (FileStream fs = new FileStream(UdpFileServer.FilePath(job.Filename), FileMode.Open, FileAccess.Read))
        {
            while (true)
            {
                if (message == $"FILE {job.Filename} CLOSE")//file already downloaded, close port and stop sending the file
                {
                    string response = $"FILE {job.Filename} CLOSE_OK";
                    byte[] byteResponse = Encoding.UTF8.GetBytes(response);
                    job.TransferSocket.Send(byteResponse, byteResponse.Length, sender);
                    job.TransferSocket.Close();
                    Console.WriteLine($"Closing {job.Filename} Download");
                    return;
                }

                if (message.StartsWith($"FILE {job.Filename} GET START "))
                {
                    try
                    {
                        string[] messageParts = message.Split(' ');//splits 0:FILE, 1:Filename, 2:GET, 3:START, 4:<start>, 5:END, 6:<end>
                        long start = long.Parse(messageParts[4]); //long in case of large file (several GB)
                        long end = long.Parse(messageParts[6]);

                        end = Math.Min(end, start + CHUNK_SIZE);//caps chunk size
                        end = Math.Min(end, (int)(fileSize - 1)); //if there are less than 1000 bytes left to send
                        
                        long length = end - start + 1;
                        
                        fs.Seek(start, SeekOrigin.Begin);//sets where in the file to read the next bytes from
                        using (BinaryReader br = new BinaryReader(fs, Encoding.ASCII, leaveOpen: true))
                        {
                            byte[] chunk = br.ReadBytes((int)length);//reads the amount of requested bytes from the offset position
                        
                            string b64Data = Convert.ToBase64String(chunk);

                            timeout = TIMEOUT_TIME;
                            success = false;
                            string response = $"FILE {job.Filename} OK START {start} END {end} DATA {b64Data}";
                            byte[] byteResponse = Encoding.ASCII.GetBytes(response);
                            for (int i = 0; i < MAX_NUM_OF_TIMEOUTS; i++)
                            {
                                job.TransferSocket.Client.ReceiveTimeout = timeout;
                                job.TransferSocket.Send(byteResponse, byteResponse.Length, sender);//send message
                                try
                                {
                                    byte[] data = job.TransferSocket.Receive(ref sender);
                                    message = Encoding.ASCII.GetString(data);
                                    success = true;
                                    break;
                                }
                                catch (SocketException)
                                {
                                    job.TransferSocket.Client.ReceiveTimeout = 1;
                                    try { while (true) job.TransferSocket.Receive(ref dummyEndpoint); }
                                    catch (SocketException) { }
                                    timeout += TIMEOUT_TIME;
                                }
                            }
                            if (!success)
                            {
                                Console.WriteLine($"ERROR {job.Filename} timeout - file abandoned");
                                job.TransferSocket.Close();
                                return;
                            }
                        }
                    }
                    catch
                    {
                        Console.WriteLine("Message Start/End not in long format");//request in wrong format
                        return;
                    }
                    
                }
                else
                {
                    // unexpected message, just receive the next one
                    byte[] data = job.TransferSocket.Receive(ref sender);
                    message = Encoding.ASCII.GetString(data);
                }
            }
        }
        
    }
}
