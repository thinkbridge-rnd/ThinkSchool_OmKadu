# Command for resource group creation
```powershell
az group create -n thinkschool-rg -l centralindia
```

# Command for creating environment:
```powershell
az containerapp env create -n thinkschool-env -g thinkschool-rg -l centralindia
```