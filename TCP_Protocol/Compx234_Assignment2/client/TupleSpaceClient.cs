using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Collections.Generic;
using System.Linq;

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
        try{
            //gets and checks arguments to create the client
            if (args.Length != 3)//checks args format
            {
                Console.WriteLine("More or less then 3 arguments given");
                return;
            }
            string serverHostname = args[0];
            string inputFile = args[2];
            int serverPort;
            try//checks port num
            {
                serverPort = int.Parse(args[1]);
            }
            catch
            {
                Console.WriteLine("Port number is not an integer");
                return;
            }
            if (!File.Exists(inputFile))//checks file exists
            {
                Console.WriteLine("File does not exist");
                return;
            }
            //creates new client and connect to server
            TcpClient client = new TcpClient();
            client.Connect(serverHostname, serverPort);
            //reads each request from the input file
            List<string> requests = new List<string>();
            using (StreamReader reader = new StreamReader(inputFile))
            {                    
                string line;

                while ((line = reader.ReadLine()) != null)
                {
                    requests.Add(line);
                }
                reader.Close();
            }

            //gets the stream between client and server and starts to write the requests and listen for responses
            NetworkStream stream = client.GetStream();
            StreamReader sReader = new StreamReader(stream);
            foreach (string request in requests)
            {
                if (!SendRequest(stream, request)) //if message failed to send
                {
                    Console.WriteLine($"Message: {request} failed to send");
                    continue; 
                }
                string responseBody = sReader.ReadLine();//listens for response
                if (responseBody == null){
                    Console.WriteLine("Server disconnected");
                    break;
                }
                int dataLength = int.Parse(responseBody.Substring(0,3)) + 1;//gets length of response from Framed protocol, corrects for 0 indexing

                //gets reponse and outputs to console
                string response = responseBody.Substring(4,dataLength); //strips length NNN from the response
                Console.WriteLine(request + ": " + response); //sometimes two messages will be printed on the same line concurrently, this is due to client threads writing at the same time wihtout atomic instructions
            }
        }
        catch (Exception ex){
            Console.WriteLine(ex.ToString());
        }
    }


    //sends the request server, returns true if request was valid and sent succesfully
    private static bool SendRequest(NetworkStream stream, string requestBody)
    {
        // TODO:
        // 1. Frame the message as "NNN body".
        // 2. Convert it to ASCII bytes.
        // 3. Write it to the stream.
        // 4. Flush the stream.
        // 5. Return true if successful, otherwise false.

        //gets the contents of the request e.g. the commands and value (for put)
        string[] messageParts = requestBody.Split(' ');
        string[] acceptedCommands = {"G", "R", "P"};//commands that the server recognises
        if (!acceptedCommands.Contains(messageParts[0]))//makes sure the command is acceptable
        {
            Console.WriteLine("Unknown Command: " + messageParts[0]);
            return false;
        }
        string message;
        //Put message has three parts: command, key and value
        if (messageParts.Length == 3)
        {
            if (!int.TryParse(messageParts[2], out _)){
                Console.WriteLine("value is not int");
                return false;
            }
            message = messageParts[0] + " " + messageParts[1] + " " + messageParts[2];
        }
        //Get and Read has two parts: Command and Key
        else if (messageParts.Length == 2){
            message = messageParts[0] + " " + messageParts[1];
        }
        else
        {
            Console.WriteLine("Invalid request format");//unexpected format
            return false;
        }
        //restricts size of message so a 3 digit NNN can correctly state message length
        if (message.Length <= 995)
        {
            message = (message.Length - 1).ToString("D3") + " " +  message+"\n";//adds length of message for Framed Protocol as a three digit number, 0 indexed NNN format
        }
        else
        {
            Console.WriteLine("Message length is too long");
            return false;
        }
        //sends the request to the server/worker over the connected stream
        try
        {
            byte[] data = Encoding.ASCII.GetBytes(message);
            stream.Write(data);
            stream.Flush();//forces the message packet to send even if it is not large
            return true;
        }
        catch (IOException e)
        {
            Console.WriteLine("Failed to send: " + e.Message);
            return false;
        } 
    }
}