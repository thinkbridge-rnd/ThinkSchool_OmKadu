CREATE DATABASE Isolation;
GO
USE Isolation;

CREATE TABLE IsolationDemo (Id INT PRIMARY KEY, Name VARCHAR(50), Balance INT);
INSERT INTO IsolationDemo VALUES (1, 'Om', 1000), (2, 'Jay', 3000), (3, 'Ram', 2500);
