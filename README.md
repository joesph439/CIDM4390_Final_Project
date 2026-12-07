# Heavy Equipment Monitoring System

## Project Overview

The Heavy Equipment Monitoring System is a full-stack web application designed to improve heavy equipment management, operational efficiency, and safety compliance within the construction industry.

The application provides a centralized platform for managing construction projects, equipment inventory, engine hours, operator activity, daily inspections, and maintenance records.

This project uses simulated equipment telemetry to demonstrate how real-time equipment monitoring could be implemented without requiring physical tracking devices.

## Problem Statement

Construction companies often rely on employees to manually record equipment usage, engine hours, inspections, and maintenance information. This process can result in human error, missing records, inaccurate equipment hours, and overlooked safety inspections.

The Heavy Equipment Monitoring System aims to reduce these issues by automating equipment monitoring and providing supervisors with better visibility into daily construction operations.

## Project Objectives

- Reduce human error in equipment usage reporting.
- Automate engine hour tracking.
- Improve equipment accountability.
- Monitor equipment utilization across construction projects.
- Improve daily inspection compliance.
- Identify equipment safety violations.
- Centralize equipment and maintenance records.
- Provide management with operational data and visualizations.

## Key Features

### Equipment Management

- Create, edit, and manage equipment inventory.
- Track equipment numbers, types, and models.
- Monitor equipment engine status.
- Track total engine hours.
- Search and filter equipment inventory.
- Place unused equipment on standby.
- Archive sold or out-of-service equipment.

### Project Management

- Create and manage construction projects.
- Assign and remove equipment from projects.
- Monitor project status.
- Track equipment utilization by project.
- Assign equipment to specific construction crews.
- Complete projects and maintain historical records.

### Construction Crew Types

- Dirt
- Asphalt
- Concrete
- Utilities

### Equipment Simulation

The application includes a simulated equipment monitoring system that represents how physical equipment could communicate with a centralized monitoring platform.

- Simulated engine startup and shutdown.
- Automatic engine hour accumulation.
- Real-time equipment status updates.
- Manual engine control.
- Automatic work schedules.
- Adjustable simulation speeds of 1x, 10x, and 60x.
- Engine hour tracking with two-decimal-place precision.

### Daily Equipment Inspections

The inspection module is designed to improve equipment safety and regulatory compliance.

- One valid daily inspection per equipment unit.
- Inspections performed by operators or crew leads.
- A 60-minute inspection grace period after engine startup.
- Automatic violation detection for missing inspections.
- Immediate alerts for serious safety defects.
- Continued engine hour tracking during inspection violations.

#### Inspection Violation

| Violation Code | Description |
| --- | --- |
| INSP-001 | Equipment operating without a valid daily inspection |

### Maintenance Management

The maintenance module is designed to support:

- Equipment maintenance records.
- Preventive maintenance scheduling.
- Maintenance tracking based on engine hours.
- Equipment service history.
- Identification of upcoming maintenance requirements.

### Dashboard and Analytics

The dashboard provides a centralized view of construction equipment and project activity.

- Equipment inventory.
- Equipment operating status.
- Engine hour statistics.
- Project equipment utilization.
- Most-used equipment.
- Inspection activity.
- Equipment status and crew assignments.

## User Roles and Permissions

| Role | Responsibilities |
| --- | --- |
| Administrator | Manage projects, equipment inventory, users, and system administration. |
| Supervisor | Manage project equipment assignments and monitor equipment activity and alerts. |
| Crew Lead | Manage equipment sessions, complete inspections, and monitor crew equipment. |
| Operator | Sign in and complete assigned equipment inspections. |

## Technology Stack

| Technology | Purpose |
| --- | --- |
| C# | Backend programming language |
| .NET 10 | Application framework |
| ASP.NET Core Razor Pages | Full-stack web application |
| Entity Framework Core | Object-relational mapping |
| SQLite | Relational database |
| ASP.NET Core Identity | Authentication and authorization |
| HTML | Web page structure |
| CSS | User interface styling |
| JavaScript | Client-side functionality |
| Visual Studio Code | Development environment |
| Git | Version control |
| GitHub | Source code management and documentation |

## System Architecture

The application follows a layered architecture that separates the user interface, business logic, and database operations.

```mermaid
flowchart TD
    A[Users] --> B[ASP.NET Core Razor Pages]
    B --> C[Application Services]
    C --> D[Entity Framework Core]
    D --> E[(SQLite Database)]
    F[Equipment Simulation Service] --> C
    C --> G[Monitoring and Alerts]
    G --> B
```

## Database Design

The database is designed to maintain relationships between construction projects, equipment, operators, inspections, maintenance records, and simulated telemetry.

Key entities include:

- Equipment
- Project
- ProjectEquipment
- EquipmentSession
- EquipmentTelemetry
- Operator
- Inspection
- DailyInspection
- Maintenance
- ApplicationUser

Equipment sessions allow multiple operators to operate different equipment throughout the workday while maintaining historical usage records.

## Installation and Setup

### Prerequisites

- .NET 10 SDK
- Git
- Visual Studio Code or Visual Studio
- Entity Framework Core CLI tools

### 1. Clone the Repository

Clone this repository using the GitHub repository URL.

### 2. Navigate to the Project Directory

```bash
cd HeavyEquipmentMonitoring
```

### 3. Restore Dependencies

```bash
dotnet restore
```

### 4. Install Entity Framework Core Tools

If the tools are not already installed:

```bash
dotnet tool install --global dotnet-ef
```

### 5. Update the Database

```bash
dotnet ef database update
```

### 6. Build the Application

```bash
dotnet build
```

### 7. Run the Application

```bash
dotnet run
```

Open the localhost URL displayed in the terminal to access the application.

## Testing

The application uses functional testing and database verification to evaluate system functionality.

Testing areas include:

- Equipment creation and modification.
- Equipment lifecycle management.
- Project creation and completion.
- Equipment assignment and removal.
- Engine startup and shutdown.
- Engine hour calculations.
- Simulation speed controls.
- Operational timestamp consistency.
- Database record accuracy.
- Inspection compliance.
- User authentication and authorization.

## Future Development

Potential future improvements include:

- Physical equipment tracking device integration.
- GPS equipment location tracking.
- CAN bus and equipment diagnostic integration.
- Mobile application development.
- Automated email and SMS notifications.
- Predictive maintenance using machine learning.
- Fuel consumption monitoring.
- Equipment idle time analysis.
- Equipment operating cost analysis.
- Cloud database integration.
- Advanced reporting and business intelligence dashboards.

## Project Limitations

This application is an academic prototype. Equipment readings, engine activity, and telemetry are simulated rather than collected directly from physical construction equipment.

Some features described in this README represent planned functionality and may still be under development.

The application is not intended to replace manufacturer-required inspections, maintenance procedures, or construction safety regulations.

## Project Status

**In Development**

This project is being developed as an academic final project to demonstrate full-stack web development, database management, software engineering, and the practical application of information systems within the construction industry.

## Author

**Joseph Barrientez**

- West Texas A&M University
- CIDM 4390 Final Project
- Fall 2026

## Acknowledgments

This project was inspired by real-world construction industry challenges involving equipment management, manual reporting, operational efficiency, and safety compliance.

The Heavy Equipment Monitoring System demonstrates how information technology can be applied to improve traditional construction operations through automation, centralized data management, and real-time monitoring.
