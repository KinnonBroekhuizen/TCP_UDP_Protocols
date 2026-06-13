using System;
using System.Net.Sockets;
using System.Text;
using System.IO;

public class TupleSpaceWorker
{   
    //worker handles a TCP client and its requests, sends back a response from the server
    public static void HandleClient(object clientObject)
    {
        // TODO:
        // 1. Cast the object to TcpClient.
        // 2. Get the NetworkStream from the client.
        // 3. Repeatedly read one request from the client using the framed protocol.
        // 4. Call TupleSpaceServer.HandleRequest(...) to process that request.
        // 5. Send the response back to the client using the framed protocol.
        // 6. Stop when the client disconnects.
        // You may create extra helper methods if you want,
        // but they are not required.
        TcpClient client = (TcpClient)clientObject;
        NetworkStream stream = client.GetStream();  
        //reader reads requests from client until there are no more requests or there is a connection error
        StreamReader reader = new StreamReader(stream);
        while(true)
        {
            try 
            {
                string requestBody = reader.ReadLine();
                if (requestBody != null){
                    int dataLength = int.Parse(requestBody.Substring(0,3)) + 1;//gets length of the message body from the framed protocol
                    string message = requestBody.Substring(4,dataLength);
                
                    string response = TupleSpaceServer.HandleRequest(message);//gets reponse to the request from the server
                    response = (response.Length - 1).ToString("D3") + " " + response + "\n";//formats response back using framed protocol, 0 indexed 3 digit message length for NNN
                    //sends response back to client
                    byte[] responseBytes = Encoding.ASCII.GetBytes(response);
                    stream.Write(responseBytes);
                    stream.Flush();  //forces the responses packet to be sent, even if the packet is not that large                 
                }
                else{
                    //request is empty: end of file
                    break;
                }          
            }
            catch (EndOfStreamException)
            {
                Console.WriteLine("Client disconnected");
                break;
            }
            catch (IOException)
            {
                Console.WriteLine("Connection Error");
                break;
            }
            
        }
        client.Close();//closes connection (opens up port)
        return;
    }
}