using System;
using System.Net.Sockets;
using System.Text;
using System.IO;

public class TupleSpaceWorker
{
    public static void HandleClient(object clientObject)
    {
        // TODO:
        // 1. Cast the object to TcpClient.
        // 2. Get the NetworkStream from the client.
        // 3. Repeatedly read one request from the client using the framed protocol.
        // 4. Call TupleSpaceServer.HandleRequest(...) to process that request.
        // 5. Send the response back to the client using the framed protocol.
        // 6. Stop when the client disconnects.
        //
        // You may create extra helper methods if you want,
        // but they are not required.
        TcpClient client = (TcpClient)clientObject;
        NetworkStream stream = client.GetStream();  
        StreamReader reader = new StreamReader(stream);
        while(true)
        {
            try 
            {
                    
                
                string requestBody = reader.ReadLine();
                if (requestBody != null){
                    int dataLength = int.Parse(requestBody.Substring(0,3));
                    string message = requestBody.Substring(4,dataLength);
                
                    string response = TupleSpaceServer.HandleRequest(message);
                    response = response.Length.ToString("D3") + " " + response + "\n";
                    byte[] responseBytes = Encoding.ASCII.GetBytes(response);
                    stream.Write(responseBytes);
                    stream.Flush();                   
                }
                else{
                    Console.WriteLine("Request is empty");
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
        client.Close();
        return;
    }
}