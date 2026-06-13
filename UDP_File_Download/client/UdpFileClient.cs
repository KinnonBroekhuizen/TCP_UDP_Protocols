using System;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.IO;
using System.Collections.Generic;

public class UdpFileClient
{
    const int CHUNK_SIZE = 999;//Maximum chunk size is zero indexed 1000 bytes to be sent at a time
    const int MAX_NUM_OF_TIMEOUTS = 5;
    const int TIMEOUT_TIME = 1000;
    public static void Main(string[] args)
    {
        if (args.Length != 3)//client args not expected
        {
            Console.Error.WriteLine("Usage: mono UdpFileClient.exe <hostname> <port> <file-list>");
            return;
        }
        IPAddress serverHostname = null;
        try//get IP address
        {
            serverHostname = IPAddress.Parse(args[0]);
        }
        catch
        {
            Console.WriteLine("Host name is not a valid IP address");
            return;
        }
        int port = 0;//get port number
        try
        {
            port = int.Parse(args[1]);
        }
        catch
        {
            Console.WriteLine("Port number is not an integer");
            return;
        }

        string fileListName = args[2];
        if (!File.Exists(fileListName))//checks file exists
        {
            Console.WriteLine("File does not exist");
            return;
        }
        
        //reads each file name to download from the input file
        List<string> files = new List<string>();
        using (StreamReader reader = new StreamReader(fileListName))
        {                    
            string line;

            while ((line = reader.ReadLine()) != null)
            {
                files.Add(line);
            }
            reader.Close();
        }
        
        UdpClient controlClient = new UdpClient(0); //client to send and receive initial download messages
        IPEndPoint serverIP = new IPEndPoint(serverHostname, port);
        IPEndPoint dummyEndpoint = new IPEndPoint(IPAddress.Any, 0);//dummy to flush port when a timeout occurs
        
        foreach (string file in files)
        {
            int timeout = TIMEOUT_TIME;
            bool success = false;//if the message was received successfully, or if the 5 timeouts occur and file is abandoned
            string message = "";
            bool abandoned = false;//if file is abandoned, move onto next file 
            //resends message until 5 timeouts have occured
            Console.Write(file);
            for (int i = 0; i < MAX_NUM_OF_TIMEOUTS; i++)
            {
                controlClient.Client.ReceiveTimeout = timeout;//set timeout time
                string downloadMsg = $"DOWNLOAD {file}";
                sendMessage(downloadMsg, serverIP, controlClient);//send download request
                try
                {
                    //wait for response
                    IPEndPoint sender = new IPEndPoint(IPAddress.Any, 0);//when a message is received (ref sender) sets sender port to send a message back to
                    byte[] data = controlClient.Receive(ref sender);
                    message = Encoding.ASCII.GetString(data).Trim();
                    success = true;
                    break;
                }
                catch (SocketException)
                {
                    //timeout then resend download request
                    //flushes port of all bytes that may impact receivership of next message
                    controlClient.Client.ReceiveTimeout = 1;
                    try { while (true) controlClient.Receive(ref dummyEndpoint); }
                    catch (SocketException) { }
                    timeout += TIMEOUT_TIME; //additive increase time until next timeout (Linear)
                }
            }
            if (!success)//max timeouts abandons file
            {
                Console.WriteLine();
                Console.WriteLine($"ERROR {file} timeout - file abandoned");
                abandoned = true;
                continue;
            }
            
            if (message.StartsWith("ERR "))//File has an error, try the next file download
            {
                Console.WriteLine();
                Console.WriteLine(message);
                continue;
            }

            if (message.StartsWith("OK"))//File is okay to be sent to client
            {
                string[] msgParts = message.Split(' '); //0:OK, 1:Filename, 2: SIZE, 3:fileSize, 4:PORT, 5:senderPort

                long size = long.Parse(msgParts[3]);//File may be big, hence why it is a long
                int senderPort = int.Parse(msgParts[5]);
                IPEndPoint worker = new IPEndPoint(serverHostname, senderPort); //sets worker endpoint for where to send messages to
                UdpClient dataClient = new UdpClient(0); //Client port where to recieve messages to
                
                long bytesReceived = 0;//how many of the file bytes have been received
                List<byte> downloadedBytes = new List<byte>();
                byte[] responseBytes = null;//bytes received from worker
                while (bytesReceived < size)
                {
                    //sets up timeout checking
                    success = false;
                    timeout = TIMEOUT_TIME;
                    long start = bytesReceived;//start next requested byte chunk at the 
                    long end = Math.Min(bytesReceived + CHUNK_SIZE, (int)(size - 1));//send/receive up to 1000 bytes at a time, if there are less than 100 bytes to go, then only the remainder is requested
                    //timeout loop
                    for (int i = 0; i < MAX_NUM_OF_TIMEOUTS; i++)
                    {
                        dataClient.Client.ReceiveTimeout = timeout;
                        string get = $"FILE {file} GET START {start} END {end}";
                        sendMessage(get, worker, dataClient);//sends message to the worker from this new client port
                        try
                        {
                            IPEndPoint dataSender = new IPEndPoint(IPAddress.Any, 0);
                            responseBytes = dataClient.Receive(ref dataSender);
                            worker = dataSender;//update worker port if it changes where it sends from, so we send to the correct server port(worker)
                            success = true;
                            break;
                        }
                        catch
                        {
                            //timeout occurs
                            dataClient.Client.ReceiveTimeout = 1;
                            try { while (true) dataClient.Receive(ref dummyEndpoint); }
                            catch (SocketException) { }
                            timeout += TIMEOUT_TIME;
                        }
                    }
                    if (!success)
                    {
                        Console.WriteLine();
                        Console.WriteLine($"ERROR {file} timeout - file abandoned");
                        abandoned = true;
                        break;
                    }                   

                    string response = Encoding.ASCII.GetString(responseBytes);
                    string[] rspParts = response.Split(' '); //0:File, 1:Filename, 2: OK, 3:START, 4:start, 5:END, 6:end, 7:DATA, 8:encoded_data
                    long rspStart = long.Parse(rspParts[4]);
                    end = long.Parse(rspParts[6]);

                    if (rspStart != start)//the worker has sent the wrong bytes, flush the port and resend request from the start requested
                    {
                        dataClient.Client.ReceiveTimeout = 1;
                        try { while (true) dataClient.Receive(ref dummyEndpoint); }
                        catch (SocketException) { }
                        continue;
                    }
                    string receivedData = rspParts[8];
                    long length = end - start + 1;
                    downloadedBytes.AddRange(Convert.FromBase64String(receivedData));//get data
                    bytesReceived += length;//updates bytes received
                    int percComplete = (int)(bytesReceived * 100 / size);//how much has been downloaded
                    Console.Write($"\r{file} {percComplete}%");
                }

                //when download is complete
                //success does not matter here, as both sides will timeout and close, its just the Close function
                timeout = TIMEOUT_TIME;
                for (int i = 0; i < MAX_NUM_OF_TIMEOUTS; i++)
                {
                    dataClient.Client.ReceiveTimeout = timeout;
                    string close = $"FILE {file} CLOSE";
                    sendMessage(close, worker, dataClient);//send close file
                    try
                    {
                        IPEndPoint dataSender = new IPEndPoint(IPAddress.Any, 0);
                        responseBytes = dataClient.Receive(ref dataSender);
                        worker = dataSender;
                        break;
                    }
                    catch
                    {
                        dataClient.Client.ReceiveTimeout = 1;
                        try { while (true) dataClient.Receive(ref dummyEndpoint); }
                        catch (SocketException) { }
                        timeout += TIMEOUT_TIME;
                    }
                }
                if (!abandoned)
                {
                    File.WriteAllBytes(file, downloadedBytes.ToArray());//create downloaded file
                    Console.Write($"\rOK {file}       ");//pad right
                    Console.WriteLine();
                }
            }            
        }
    }

    //Helper method to send a message to a destination
    private static void sendMessage(string msg, IPEndPoint destination, UdpClient client)
    {
        byte[] msgBytes = Encoding.ASCII.GetBytes(msg);
        client.Send(msgBytes, msgBytes.Length, destination);
    }
}
