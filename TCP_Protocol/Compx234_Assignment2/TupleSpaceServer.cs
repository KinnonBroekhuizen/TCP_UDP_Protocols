using System;
using System.Collections.Generic;
using System.Net.Security;
using System.Net.Sockets;
using System.Threading;

public class TupleSpaceServer
{

    #region  Global Variables

    private static readonly Dictionary<string, string> tupleSpace = new Dictionary<string, string>();
    
    private static readonly object stateLock = new object(); //lock to prevent multiple threads accessing tuple space

    //tuple space stats
    private static int totalClients = 0;
    private static int totalOperations = 0;
    private static int readCount = 0;
    private static int getCount = 0;
    private static int putCount = 0;
    private static int errorCount = 0;

    //port number for server
    private static int port = 0;

    #endregion

    #region Getters and Setters
    
    #endregion
    
    public static void Main(string[] args)
    {
        // TODO:
        // Check that exactly one command-line argument was given.
        // Convert it to an integer port number.
        // Check that the port is in the range 50000 to 59999.
        // If invalid, print:
        //      Usage: mono TupleSpaceServer.exe <port>
        //    and stop.
        //check correct argument is correct length and format and sets the port number
        if (args.Length == 1)
        {
            try
            {
                port = int.Parse(args[0]);
                if (!(port >= 50000 && port <= 59999))
                {
                    Console.WriteLine("Usage: mono TupleSpaceServer.exe "+ port);
                    return;
                }
            }
            catch
            {
                Console.WriteLine("Port number is not an int");
                return;
            }
        }
        else
        {
            Console.WriteLine("Argument amount not expected, expecting 1 for the port number");
            return;
        }

        // Create and start a TCP listener on the port.
        // Start a background thread that runs PrintStatsLoop().
        TcpListener listener = new TcpListener(port);
        listener.Start();
        Thread statsPrintThread = new Thread(PrintStatsLoop);
        statsPrintThread.Start();
        // STAGE 1:
        // Accept one client connection.
        // Increase totalClients safely.
        // Create a worker thread for that client.
        // Pass the accepted TcpClient into the worker thread.
        // Wait for the worker thread to finish.
        // while (true)
        // {
        //     TcpClient client = listener.AcceptTcpClient();
        //     lock (stateLock)
        //     {
        //         totalClients ++;
        //     }
        //     Thread worker = new Thread(TupleSpaceWorker.HandleClient);
        //     worker.Start(client);
        //     worker.Join();
        //     Console.WriteLine("Done");
        //     break;
        // }
        // Console.WriteLine("Done");
        

        
        // STAGE 2:
        // Change the server so it accepts clients in a loop.
        // Start a new worker thread for each client.
        // Do not wait immediately for each worker thread.
        List<Thread> workers = new List<Thread>();//stores each worker
        while (true){
            TcpClient client = listener.AcceptTcpClient();
            lock (stateLock)
            {
                totalClients ++;
            }
            //creates new worker in a new thread and runs it in the backgroun
            Thread worker = new Thread(new ParameterizedThreadStart(TupleSpaceWorker.HandleClient));
            worker.IsBackground = true;
            worker.Start(client);
            workers.Add(worker);
        }
    }

    //Handles a request sent to the worker, determines reuest instruction and access tuple space to deal with that request
    public static string HandleRequest(string requestBody)
    {
        // TODO:
        // Parse the request body.
        // Work out whether the request is READ, GET, or PUT.
        // Access tupleSpace.
        // Update the counters.
        // Return the correct response string.
        // When multiple worker threads are running, shared state must be protected.
        //request body is in format "L KEY Value" where L is G,P or R and value is only there for a put request
        Char messageRequest = requestBody[0]; //instruction of the request
        //read returns the value at specified key
        if(messageRequest == 'R')
        {
            string key = requestBody.Substring(2, requestBody.Length - 2);//gets key from request
            lock (stateLock)
            {
                //put these above the error check to match the way the sample stats have been provided, 
                //but it is unintutive to include an unsuccessful operation in these counts
                totalOperations ++;
                readCount ++;
                if (!tupleSpace.ContainsKey(key))
                {
                    errorCount++;
                    return $"ERR {key} does not exist";
                }
            }
            return $"OK ({key}, {tupleSpace[key]}) read";
        }
        //get returns the value at specified key and removes the entry from the dictionary
        else if (messageRequest == 'G')
        {
            string key = requestBody.Substring(2, requestBody.Length - 2); //gets key from request
            string value;
            lock (stateLock)
            {  
                totalOperations ++;
                getCount ++;
                if (!tupleSpace.ContainsKey(key))
                {
                    errorCount++;
                    return $"ERR {key} does not exist";
                }
                value = tupleSpace[key];
                tupleSpace.Remove(key);
            }
            return $"OK ({key}, {value}) removed";
        }
        //Put request enters a new value into the tuple space at a specified key
        else
        {
            string messageBody = requestBody.Substring(2, requestBody.Length -2);
            string[] keyAndValue = messageBody.Split(" ");
            string key = keyAndValue[0];
            string value = keyAndValue[1];
            lock (stateLock)
            {
                totalOperations ++;
                putCount++;
                if (tupleSpace.ContainsKey(key))
                {
                    errorCount++;
                    return $"ERR {key} already exists";
                }
                tupleSpace.Add(key, value); 
            }
            return $"OK ({key}, {value}) added";
        }
    }

    //prints the tuple stats every 10s
    private static void PrintStatsLoop()
    {
        Console.WriteLine("Server started on port " + port);
        while (true)
        {
            Thread.Sleep(10000);
            PrintStats();
        }
    }

    //prints tuple space stats
    private static void PrintStats()
    {
        // TODO:
        // Print the current tuple space statistics.
        // This method should read shared data safely.
        Console.WriteLine();
        Console.WriteLine("-- Tuple Space Stats --");

        //safely accesses tuplespace to get stats
        lock (stateLock)
        {
            int count = tupleSpace.Count;
            double avgTupleSize = 0;
            int totalTupleSize = 0;
            double avgKeySize = 0;
            int totalKeySize = 0;
            double avgValueSize = 0;
            int totalValueSize = 0;
            //calculate avgs
            foreach (string key in tupleSpace.Keys){
                string value = tupleSpace[key];
                totalTupleSize += key.Length + value.Length;
                totalKeySize += key.Length;
                totalValueSize += value.Length;
            }
            avgTupleSize = (double)totalTupleSize/count;
            avgKeySize = (double)totalKeySize/count;
            avgValueSize = (double)totalValueSize/count;
            
            Console.WriteLine("Tuples: " + count);
            Console.WriteLine("Avg Tuple Size: " + avgTupleSize.ToString("F2"));
            Console.WriteLine("Avg Key Size: " + avgKeySize.ToString("F2"));
            Console.WriteLine("Avg Value Size: " + avgValueSize.ToString("F2"));
            Console.WriteLine("Clients: " + totalClients);
            Console.WriteLine("Operations: " + totalOperations);
            Console.WriteLine("Reads: " + readCount);
            Console.WriteLine("Gets: " + getCount);
            Console.WriteLine("Puts: " + putCount);
            Console.WriteLine("Errors: " + errorCount);
            Console.WriteLine();
        }
        
        
    }
}