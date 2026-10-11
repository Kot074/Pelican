const { execSync } = require('child_process');
const fs = require('fs');
try {
  const result = execSync('npx ng build', {
    cwd: 'D:\\Laboratory\\HomeProjects\\Pelican\\Pelican.UI',
    encoding: 'utf8',
    stdio: ['pipe', 'pipe', 'pipe']
  });
  fs.writeFileSync('build_output.txt', result, 'utf8');
} catch (error) {
  fs.writeFileSync('build_output.txt', error.stdout + error.stderr, 'utf8');
}
