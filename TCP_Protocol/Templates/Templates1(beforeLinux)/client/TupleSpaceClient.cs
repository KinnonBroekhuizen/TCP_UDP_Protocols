using System;
using System.IO;
using System.Net.Sockets;
using System.Text;

public class TupleSpaceClient
{
    public static void Main(string[] args)
    {
        // TODO:
        // 1. Check that exactly three command-line arguments were given:
        //      - server hostname
        //      - server port
        //      - input file
        //
        // 2. Convert the port number to an integer.
        // 3. Check that the input file exists.
        // 4. Connect to the server using TcpClient.
        // 5. Open the input file and read each request line.
        // 6. Convert each request into the short protocol form.
        // 7. Send the request to the server using the framed protocol.
        // 8. Read the framed response from the server.
        // 9. Print the original request and the server response.
        //
        // You may write extra helper methods if you want,
        // but they are not required.
        string serverHostname = args[0];
        string inputFile = args[2];
        int serverPort;
        if (args.Length != 3)
        {
            Console.WriteLine("More or less then 3 arguments given");
            return;
        }
        
        try
        {
            serverPort = int.Parse(args[1]);
        }
        catch
        {
            Console.WriteLine("Port number is not an integer");
            return;
        }
        if (!File.Exists(inputFile))
        {
            Console.WriteLine("File does not exist");
            return;
        }
        TcpClient server = new TcpClient(123);
        server.Connect(serverHostname, serverPort);
        List<string> requests = new List<string>();
        using (StreamReader reader = new StreamReader(inputFile))
        {   
                        
            string line;
            while (line = reader.ReadLine() != null)
            {
                requests.Add(line);
            }
            reader.Close();
        }
        foreach (string request in requests)
        {
            if (SendRequest(server.GetStream(), request)) Console.WriteLine($"Message: {request} sent succesfully");
            else Console.WriteLine($"Message: {request} failed to send");
        }

        NetworkStream stream = server.GetStream();
        byte[] dataLengthBytes = new byte[4];
        stream.ReadExactly(dataLengthBytes, 0, 4);
        int dataLength = int.Parse(Encoding.ASCII.GetString(dataLengthBytes).Substring(0,3));

        byte[] responseBytes = new byte[dataLength];
        stream.ReadExactly(responseBytes, 0, dataLength);
        string response = Encoding.ASCII.GetString(responseBytes);

        Console.WriteLine(requests + ": " + response);
    }



    private static bool SendRequest(NetworkStream stream, string requestBody)
    {
        // TODO:
        // 1. Frame the message as "NNN body".
        // 2. Convert it to ASCII bytes.
        // 3. Write it to the stream.
        // 4. Flush the stream.
        // 5. Return true if successful, otherwise false.
        string[] messageParts = requestBody.Split(' ');
        string[] acceptedCommands = {"G", "R", "P"};
        if(messageParts[0] == "GET")
        {
            messageParts[0] = "G";
        }
        else if (messageParts[0] == "READ")
        {
            messageParts[0] = "R";
        }
        else if (messageParts[0] == "PUT")
        {
            messageParts[0] = "P";
        }
        else if (!acceptedCommands.Contains(messageParts[0]))
        {
            Console.WriteLine("Unknown Command: " + messageParts[0]);
            return false;
        }
        string message;
        if (messageParts.Length == 3)
        {
            if (!int.TryParse(messageParts[2])){
                Console.WriteLine("value is not int");
                return false;
            }
            message = messageParts[0] + " " + messageParts[1] + " " + messageParts[2];
        }
        else if (messageParts.Length == 2){
            message = messageParts[0] + " " + messageParts[1];
        }
        else
        {
            Console.WriteLine("Invalid request format");
            return false;
        }
        if (message.Length <= 995)
        {
            message = message.Length.ToString("D3") + " " +  message;
        }
        else
        {
            Console.WriteLine("Message length is too long");
            return false;
        }
        try
        {
            byte[] data = Encoding.ASCII.GetBytes(message);
            stream.Write(data);
            stream.Flush();
            return true;
        }
        catch (IOException e)
        {
            Console.WriteLine("Failed to send: " + e.Message);
            return false;
        } 
    }
}