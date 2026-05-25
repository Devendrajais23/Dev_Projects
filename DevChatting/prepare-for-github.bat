@echo off
echo ========================================
echo   Preparing DevChatting for GitHub
echo ========================================
echo.

echo Initializing Git repository...
git init

echo Adding all files...
git add .

echo Creating initial commit...
git commit -m "Initial commit - DevChatting ready for deployment"

echo.
echo ========================================
echo   NEXT STEPS:
echo ========================================
echo.
echo 1. Go to: https://github.com/new
echo 2. Create a new repository (name it: DevChatting)
echo 3. Copy the repository URL
echo 4. Run these commands:
echo.
echo    git remote add origin [YOUR-REPO-URL]
echo    git branch -M main
echo    git push -u origin main
echo.
echo 5. Then go to Railway.app and deploy from GitHub
echo.
echo Your app will be live on the internet!
echo.
pause