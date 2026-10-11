@echo off
setlocal

set ENV=%1
if "%ENV%"=="" set ENV=test

if "%ENV%"=="test" (
    set PROJECT_NAME=test-pelican
    set COMPOSE_FILE=test.docker.compose.yml
) else if "%ENV%"=="prod" (
    set PROJECT_NAME=pelican
    set COMPOSE_FILE=docker-compose.yml
) else (
    echo Error: unknown environment "%ENV%"
    echo Usage: deploy.bat test or deploy.bat prod
    exit /b 1
)

echo ============================================
echo Deploy environment: %ENV%
echo Project: %PROJECT_NAME%
echo File: %COMPOSE_FILE%
echo ============================================

docker compose -p %PROJECT_NAME% down 2>nul

set COMPOSE_PROJECT_NAME=%PROJECT_NAME%
docker compose -f %COMPOSE_FILE% up -d --build

if %errorlevel% equ 0 (
    echo.
    echo ============================================
    echo Deploy completed successfully!
    echo ============================================
    echo.
    docker compose -p %PROJECT_NAME% ps
) else (
    echo.
    echo ============================================
    echo ERROR: deploy failed!
    echo ============================================
    exit /b 1
)
