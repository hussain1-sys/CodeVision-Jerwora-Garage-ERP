\# Jerwora Garage ERP



\### Garage \& Automotive Service Management System



\*\*Full Stack Business Application | ASP.NET Core (.NET 10) | Angular | SQL Server\*\*



\## Project Overview



Jerwora Garage ERP is a garage and automotive service management application designed to organize vehicle reception, customer records, job cards, service operations, invoicing, payments, and reporting.



\## Core Modules



\- Customer Management

\- Vehicle Management

\- Vehicle Reception

\- Job Cards and Service Tracking

\- Garage Invoicing and Payments

\- Sales Reports

\- AI-Assisted Vehicle Diagnosis

\- Offline Synchronization Components



\## Technology Stack



\*\*Backend:\*\* C#, ASP.NET Core Web API, .NET 10



\*\*Frontend:\*\* Angular, TypeScript



\*\*Database:\*\* Microsoft SQL Server



\*\*Data Access:\*\* ADO.NET, Microsoft.Data.SqlClient



\*\*Architecture:\*\* REST APIs, Dependency Injection, Repository Classes, Asynchronous Programming



\## Technical Highlights



\### Unified Job Card Creation



The backend coordinates customer identification, vehicle identification, vehicle reception, and job card creation within a SQL Server transaction.



The implementation uses `IsolationLevel.Serializable`, parameterized SQL queries, asynchronous database operations, and transaction commit/rollback handling.



\### Secure API Design



The Job Cards API uses authorization, request validation, dependency injection, and structured error logging.



\### Database Integration



The system demonstrates SQL joins, relational data retrieval, and ADO.NET database access.



\## Source Code Samples



Selected and reviewed source code samples will be published in:



\- `backend-samples/`

\- `frontend-samples/`

\- `database-samples/`



These are portfolio samples, not a complete standalone application.



\## Screenshots



Screenshots using demonstration data will be added to the `screenshots/` directory.



\## Developer



\*\*Code Vision\*\*



Website: https://codevisionbh.com



Technologies: C# | .NET | Angular | TypeScript | SQL Server | ERP | SaaS

\## Transactional Garage Invoicing



The Garage ERP backend demonstrates an invoice processing workflow using ASP.NET Core, C#, ADO.NET, and Microsoft SQL Server.



The workflow includes:



\- Validating the job card and its invoice status.

\- Checking for duplicate invoice identifiers.

\- Creating sales master and detail records.

\- Posting customer receivables and service revenue entries.

\- Closing the job card after successful invoice processing.

\- Committing or rolling back the SQL transaction.



\*\*Implementation highlights:\*\* Async/await, parameterized SQL, transaction management, SQL locking hints, structured logging, and exception handling.



\*\*Current limitation:\*\* The reviewed invoice workflow rejects job cards containing non-zero tax or discount amounts until the corresponding integration is implemented.



\# Jerwora Garage ERP



\## Code Vision | Software Portfolio



A modern garage and automotive service management ERP.



\### Technology Stack

\- ASP.NET Core Web API

\- .NET 10

\- Angular

\- SQL Server

\- REST API



\### Main Modules

\- Dashboard

\- Customer Management

\- Vehicle Management

\- Work Orders

\- Job Cards

\- Mechanics

\- Spare Parts Inventory

\- Purchases and Sales

\- Invoices and Payments

\- Accounting

\- Financial Reports



\### Architecture

\- Backend: ASP.NET Core Web API

\- Frontend: Angular

\- Database: Microsoft SQL Server



\### Screenshots

Coming soon.



\### Developer

Code Vision



https://codevisionbh.com



