using System;
using System.Net.Sockets;
using System.Text;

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
        byte[] dataLengthBytes = new byte[4];
        stream.ReadExactly(dataLengthBytes, 0, 4);
        int dataLength = int.Parse(Encoding.ASCII.GetString(dataLengthBytes).Substring(0,3));

        byte[] messageBytes = new byte[dataLength];
        stream.ReadExactly(messageBytes, 0, dataLength);
        string message = Encoding.ASCII.GetString(messageBytes);
        string response = TupleSpaceServer.HandleRequest(message);
        stream.read
        response = response.Length.ToString("D3") + " " + response;
        byte[] responseBytes = Encoding.ASCII.GetBytes(response);
        stream.Write(responseBytes);
        stream.Flush();
        
        client.Close();
    }
}