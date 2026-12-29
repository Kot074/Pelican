import {createHash, randomUUID} from 'node:crypto';
import {readFile, rename, writeFile} from 'node:fs/promises';

const fileName = 'npm-11.16.0.tgz';
const archivePath = `/root/.npm/${fileName}`;
const integrity = 'A74XL8OxmcegZDMWPkWb5bEQppg8HdYwW3rBD2sPoS4UQHVajfaxBkqyzLeJ3wR0kZ+5xoTjItxXaF7eIXUsyw==';

function isVerified(archive) {
  return createHash('sha512').update(archive).digest('base64') === integrity;
}

const cachedArchive = await readFile(archivePath).catch(error => {
  if (error.code !== 'ENOENT') throw error;
});

if (!cachedArchive || !isVerified(cachedArchive)) {
  const registries = ['https://registry.npmjs.org', 'https://registry.npmmirror.com'];
  let archive;
  for (const registry of registries) {
    try {
      const response = await fetch(`${registry}/npm/-/${fileName}`, {signal: AbortSignal.timeout(30_000)});
      if (!response.ok) throw new Error(`HTTP ${response.status}`);
      const downloaded = Buffer.from(await response.arrayBuffer());
      if (!isVerified(downloaded)) throw new Error('npm archive integrity check failed');
      archive = downloaded;
      break;
    } catch (error) {
      console.warn(`Could not download ${fileName} from ${registry}: ${error.message}`);
    }
  }

  if (!archive) throw new Error(`Could not obtain a verified ${fileName}`);
  const temporaryPath = `${archivePath}.${randomUUID()}.tmp`;
  await writeFile(temporaryPath, archive);
  await rename(temporaryPath, archivePath);
}
